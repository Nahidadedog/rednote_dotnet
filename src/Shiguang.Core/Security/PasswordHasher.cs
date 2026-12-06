namespace Shiguang.Core.Security;

/// <summary>密码哈希，对应 golang.org/x/crypto/bcrypt。纯函数封装。</summary>
public static class PasswordHasher
{
    public static string Hash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, workFactor: 10);

    public static bool Verify(string password, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }
}
