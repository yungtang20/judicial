using System.Security.Cryptography;
using System.Text;

namespace Judicial3.Ai;

public sealed class DpapiSecretStore : IAiKeyProvider
{
    private readonly string directory;

    public DpapiSecretStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        this.directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(this.directory);
    }

    public void Save(string name, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Path.GetFileName(name) != name) throw new ArgumentException("Name must be a file name.", nameof(name));
        ArgumentNullException.ThrowIfNull(secret);
        byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.CurrentUser);
        string path = Path.Combine(directory, name + ".dpapi");
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(encrypted);
    }

    public string? Load(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Path.GetFileName(name) != name) throw new ArgumentException("Name must be a file name.", nameof(name));
        string path = Path.Combine(directory, name + ".dpapi");
        if (!File.Exists(path)) return null;
        byte[] encrypted = File.ReadAllBytes(path);
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser));
    }

    public bool Clear(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Path.GetFileName(name) != name) throw new ArgumentException("Name must be a file name.", nameof(name));
        string path = Path.Combine(directory, name + ".dpapi");
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }
}
