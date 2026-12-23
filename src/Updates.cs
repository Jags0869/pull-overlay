using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// The signature covers the app identity, release number and exact package digest.
internal class Release {
    internal Version Version;
    internal string Digest;
    internal string Manifest;
    internal static Release Parse(string text) {
        string[] lines = text.Trim().Replace("\r","").Split('\n');
        if (lines.Length != 3 || !Regex.IsMatch(lines[0], @"^\d+\.\d+\.\d+$") ||
            !Regex.IsMatch(lines[1], "^[A-F0-9]{64}$"))
            throw new InvalidDataException("Invalid release metadata");
        using (var key = new RSACryptoServiceProvider()) {
            key.PersistKeyInCsp = false;
            using (var reader = new StreamReader(typeof(Release).Assembly.GetManifestResourceStream("release-public.xml")))
                key.FromXmlString(reader.ReadToEnd());
            byte[] message = Encoding.ASCII.GetBytes("PullOverlay/v1\n" + lines[0] + "\n" + lines[1]);
            if (!key.VerifyData(message, "SHA256", Convert.FromBase64String(lines[2])))
                throw new CryptographicException("Invalid signature");
        }
        return new Release { Version = new Version(lines[0]), Digest = lines[1], Manifest = text };
    }
    internal void Verify(byte[] data) {
        using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(data)).Replace("-","") != Digest)
                throw new InvalidDataException("Invalid package checksum");
    }
}

internal static class Updates {
    const string Root = "https://github.com/Jags0869/pull-overlay/releases/";
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "PullOverlay");
    internal static void Record(string result) {
        try {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder,"update-status.txt"), DateTime.UtcNow.ToString("u")+" "+result);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    static HttpClient Client(int seconds, int limit) {
        var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(seconds);
        http.MaxResponseContentBufferSize = limit;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("PullOverlay/1.2");
        http.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
        return http;
    }
    internal static Release Latest() {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        using (var http = Client(4,8192))
            return Release.Parse(http.GetStringAsync(Root+"latest/download/Pull.update").GetAwaiter().GetResult());
    }
    internal static byte[] Fetch(Release release) {
        using (var http = Client(30, 32*1024*1024)) {
            string url = Root+"download/v"+release.Version+"/Pull.package";
            byte[] data = http.GetByteArrayAsync(url).GetAwaiter().GetResult();
            release.Verify(data);
            return data;
        }
    }
    internal static string Cache { get { return Path.Combine(Folder,"verified.pack"); } }
    internal static void Save(string path, Release release, byte[] bytes) {
        release.Verify(bytes);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using (var writer = new BinaryWriter(File.Open(temp,FileMode.CreateNew))) {
                writer.Write(release.Manifest);
                writer.Write(bytes);
            }
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
    internal static byte[] Read(string path, out Release release) {
        using (var reader = new BinaryReader(File.OpenRead(path))) {
            if(reader.BaseStream.Length > 32*1024*1024+8192) throw new InvalidDataException();
            release = Release.Parse(reader.ReadString());
            byte[] data = reader.ReadBytes((int)(reader.BaseStream.Length-reader.BaseStream.Position));
            release.Verify(data);
            return data;
        }
    }
}
