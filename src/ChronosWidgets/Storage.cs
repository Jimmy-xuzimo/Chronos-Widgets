using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace ChronosWidgets;
public sealed class Storage
{
    public string DirectoryPath { get; }

    public Storage(string? path = null)
    {
        DirectoryPath = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChronosWidgets");
        Directory.CreateDirectory(DirectoryPath);
    }

    public AppSettings Load()
    {
        try
        {
            var p = Path.Combine(DirectoryPath, "settings.json");
            if (File.Exists(p) && new FileInfo(p).Length > 1024 * 1024)
                throw new FormatException("配置过大");
            if (!File.Exists(p))
                return new()
                {
                    Dark = SystemDark()
                };
            var c = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(p), Json.Options) ?? new();
            bool migrated = c.SchemaVersion == 1;
            if (migrated)
            {
                string backup = Path.Combine(DirectoryPath, "settings.v1.backup.json");
                if (!File.Exists(backup)) File.Copy(p, backup);
            }
            c.Validate();
            if (migrated) Save(c);
            return c;
        }
        catch
        {
            return new()
            {
                Dark = SystemDark()
            };
        }
    }

    public void Save(AppSettings settings)
    {
        settings.Validate();
        Atomic("settings.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(settings, Json.Options)));
    }

    public void SaveSecret(LoginSecret secret) => Atomic("credentials.dat", Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(secret)), true));
    public LoginSecret? ReadSecret()
    {
        try
        {
            var p = Path.Combine(DirectoryPath, "credentials.dat");
            if (!File.Exists(p) || new FileInfo(p).Length > 65536)
                return null;
            return JsonSerializer.Deserialize<LoginSecret>(Encoding.UTF8.GetString(Protect(File.ReadAllBytes(p), false)));
        }
        catch
        {
            return null;
        }
    }

    public void ClearSecret()
    {
        var p = Path.Combine(DirectoryPath, "credentials.dat");
        if (File.Exists(p))
            File.Delete(p);
    }

    void Atomic(string name, byte[] value)
    {
        var p = Path.Combine(DirectoryPath, name);
        File.WriteAllBytes(p + ".tmp", value);
        File.Move(p + ".tmp", p, true);
    }

    public static bool SystemDark()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("AppsUseLightTheme")is int v && v == 0;
    }

    public static bool StartupEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            return k?.GetValue("ChronosWidgets") != null;
        }

        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (value)
                k.SetValue("ChronosWidgets", "\"" + Environment.ProcessPath + "\" --background");
            else
                k.DeleteValue("ChronosWidgets", false);
        }
    }

    public static string Export(AppSettings settings)
    {
        var safe = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings, Json.Options), Json.Options)!;
        foreach (var w in safe.Widgets)
        {
            w.Binding = "";
            w.Filter = "";
            w.Title = "";
            w.Monitor = "";
        }

        safe.Screens.Clear(); // Hardware identity and desktop exclusion positions are private.

        return JsonSerializer.Serialize(safe, Json.Options);
    }

    public static AppSettings Import(string value)
    {
        if (value.Length > 1024 * 1024)
            throw new FormatException("布局文件过大");
        var c = JsonSerializer.Deserialize<AppSettings>(value, Json.Options) ?? throw new FormatException("布局文件为空");
        c.Validate();
        return c;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Blob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptProtectData(ref Blob input, string description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr pointer);
    static byte[] Protect(byte[] data, bool encrypt)
    {
        var input = new Blob
        {
            Size = data.Length,
            Data = Marshal.AllocHGlobal(data.Length)
        };
        Marshal.Copy(data, 0, input.Data, data.Length);
        Blob output = default;
        try
        {
            bool ok = encrypt ? CryptProtectData(ref input, "Chronos Widgets", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output) : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok)
                throw new InvalidOperationException("Windows 凭据加密失败");
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, result.Length);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(input.Data);
            if (output.Data != IntPtr.Zero)
                LocalFree(output.Data);
        }
    }
}
