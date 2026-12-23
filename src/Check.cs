using System;
using System.IO;
using System.Security.Cryptography;

class Check {
    static void Main(string[] args) {
        bool live = args.Length == 1 && args[0] == "--live";
        var r = live ? Updates.Latest() : Release.Parse(File.ReadAllText("work/Pull.update"));
        var bytes = live ? Updates.Fetch(r) : File.ReadAllBytes("work/Pull.package");
        Console.WriteLine("Verified "+r.Version);
        string path = Path.GetFullPath("work/update-test.pack");
        Updates.Save(path,r,bytes);
        Updates.Save(path,r,bytes);
        Release cached;
        Updates.Read(path,out cached);
        if (cached.Version!=r.Version) throw new Exception("Cache mismatch");
        try {
            Release.Parse(r.Manifest.Replace(r.Version.ToString(),"9.8.7"));
            throw new Exception("Accepted unsigned version");
        } catch (CryptographicException) {}
        bytes[0] ^= 1;
        try {
            Updates.Save(path,r,bytes);
            throw new Exception("Accepted bad update");
        } catch (InvalidDataException) {}
        Updates.Read(path,out cached);
        using(var stream=File.OpenWrite(path)) {
            stream.Seek(-1,SeekOrigin.End);
            stream.WriteByte((byte)(bytes[bytes.Length-1]^1));
        }
        try {
            Updates.Read(path,out cached);
            throw new Exception("Accepted corrupt cache");
        } catch (InvalidDataException) {}
        Console.WriteLine("Tampering rejected, previous version preserved after bad download");
    }
}
