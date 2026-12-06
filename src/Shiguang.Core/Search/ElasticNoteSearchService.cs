using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Elastic.Clients.Elasticsearch.Mapping;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shiguang.Core.Configuration;

namespace Shiguang.Core.Search;

/// <summary>
/// Elasticsearch 笔记全文检索实现（Elastic.Clients.Elasticsearch 9.x）。
/// 与缓存同样采用“尽力而为”：ES 不可用时记录日志并返回 Available=false，业务回退到数据库 ILIKE。
/// </summary>
public sealed class ElasticNoteSearchService : INoteSearchService
{
    private readonly ILogger<ElasticNoteSearchService> _logger;
    private readonly ElasticsearchClient? _client;
    private readonly string _index;
    private readonly bool _available;

    public ElasticNoteSearchService(IOptions<AppSettings> settings, ILogger<ElasticNoteSearchService> logger)
    {
        _logger = logger;
        _index = settings.Value.Elastic.NoteIndex;
        try
        {
            var clientSettings = new ElasticsearchClientSettings(new Uri(settings.Value.Elastic.Uri))
                .DefaultIndex(_index)
                .EnableHttpCompression()
                .RequestTimeout(TimeSpan.FromSeconds(5))
                .DisableDirectStreaming();
            _client = new ElasticsearchClient(clientSettings);
            _available = true;
            logger.LogInformation("Elasticsearch 客户端已初始化 {Uri}", settings.Value.Elastic.Uri);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Elasticsearch 初始化失败，搜索将回退数据库：{Message}", ex.Message);
        }
    }

    public bool Available => _available;

    public async Task EnsureIndexAsync()
    {
        if (!_available) return;
        try
        {
            var exists = await _client!.Indices.ExistsAsync(_index);
            if (exists.Exists) return;

            var response = await _client.Indices.CreateAsync(_index, c => c
                .Settings(s => s.NumberOfShards(1).NumberOfReplicas(0))
                .Mappings(m => m.Properties(new Properties
                {
                    { "id", new LongNumberProperty() },
                    { "userId", new LongNumberProperty() },
                    // 内置 standard 分词器会把每个汉字拆成单字词元，搜"猫"也能命中"橘猫"
                    { "title", new TextProperty() },
                    { "content", new TextProperty() },
                    { "tags", new TextProperty() },
                    { "status", new IntegerNumberProperty() },
                    { "createTime", new LongNumberProperty() },
                })));

            if (!response.IsValidResponse)
                _logger.LogWarning("ES 索引创建返回异常：{Error}", response.DebugInformation);
            else
                _logger.LogInformation("ES 索引 {Index} 已就绪", _index);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("ES 建索引失败，搜索将回退数据库：{Message}", ex.Message);
        }
    }

    public async Task IndexAsync(NoteSearchDocument doc)
    {
        if (!_available) return;
        try
        {
            var resp = await _client!.IndexAsync(doc, i => i.Index(_index).Id(doc.Id));
            if (!resp.IsValidResponse)
                _logger.LogDebug("ES 索引写入失败 note={Id}: {Error}", doc.Id, resp.DebugInformation);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ES 索引写入异常 note={Id}: {Message}", doc.Id, ex.Message);
        }
    }

    public async Task UpdateDeletedAsync(long noteId)
    {
        if (!_available) return;
        try
        {
            await _client!.UpdateAsync<NoteSearchDocument, object>(
                _index, noteId, u => u.Doc(new { status = 1 }));
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ES 状态更新异常 note={Id}: {Message}", noteId, ex.Message);
        }
    }

    public async Task RemoveAsync(long noteId)
    {
        if (!_available) return;
        try
        {
            await _client!.DeleteAsync(_index, noteId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ES 删除异常 note={Id}: {Message}", noteId, ex.Message);
        }
    }

    public async Task<SearchResult> SearchIdsAsync(string keyword, int page, int limit)
    {
        if (!_available || string.IsNullOrWhiteSpace(keyword)) return SearchResult.Unavailable;
        try
        {
            var kw = keyword.Trim();
            var from = (Math.Max(1, page) - 1) * limit;

            // 不传 Sort：ES 默认按相关度得分 _score 降序，配合上面的字段加权（标题×3、标签×2）
            var response = await _client!.SearchAsync<NoteSearchDocument>(s => s
                .Indices(_index)
                .From(from).Size(limit)
                .Query(q => q
                    .Bool(b => b
                        .Must(must => must.Term(t => t.Field("status").Value(0)))
                        .Should(
                            sh => sh.Match(m => m.Field("title").Query(kw).Operator(Operator.And).Boost(3)),
                            sh => sh.Match(m => m.Field("content").Query(kw).Operator(Operator.And)),
                            sh => sh.Match(m => m.Field("tags").Query(kw).Operator(Operator.And).Boost(2)))
                        .MinimumShouldMatch(1))));

            if (!response.IsValidResponse)
            {
                _logger.LogDebug("ES 检索失败，回退数据库：{Error}", response.DebugInformation);
                return SearchResult.Unavailable;
            }

            var ids = response.Hits
                .Select(h => h.Id)
                .Where(id => long.TryParse(id, out _))
                .Select(long.Parse)
                .ToArray();
            return new SearchResult(true, ids, response.Total);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ES 检索异常，回退数据库：{Message}", ex.Message);
            return SearchResult.Unavailable;
        }
    }
}
