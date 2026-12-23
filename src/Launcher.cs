using System;
using System.IO;
using System.Reflection;
[assembly: AssemblyVersion("1.6.1.0")]
[assembly: AssemblyFileVersion("1.6.1.0")]

class Launcher {
    static Assembly LoadOverlay(byte[] bytes) {
        var app = Assembly.Load(bytes);
        if (app.EntryPoint == null || app.GetType("Pull") == null)
            throw new InvalidDataException("Missing overlay entry point");
        return app;
    }

    [STAThread] static void Main(string[] args) {
        var version = new Version(typeof(Launcher).Assembly.GetName().Version.ToString(3));
        Assembly app = null;
        if (Array.IndexOf(args, "--test") < 0 && Array.IndexOf(args, "--offline") < 0) {
            try {
                if (File.Exists(Updates.Cache)) {
                    Release cached;
                    byte[] data = Updates.Read(Updates.Cache, out cached);
                    if (cached.Version > version) {
                        app = LoadOverlay(data);
                        version = cached.Version;
                    }
                }
            } catch (Exception ex) { Updates.Record("Ignored cache "+ex.GetType().Name); }
            try {
                Release latest = Updates.Latest();
                if (latest.Version > version) {
                    byte[] data = Updates.Fetch(latest);
                    var updated = LoadOverlay(data);
                    Updates.Save(Updates.Cache, latest, data);
                    app = updated;
                    version = latest.Version;
                    Updates.Record("Installed "+version);
                } else Updates.Record("Up to date "+version);
            } catch (Exception ex) {
                Updates.Record("Using "+version+" after update check failed: "+ex.GetType().Name);
            }
        }
        if (app == null) {
            using (var stream = typeof(Launcher).Assembly.GetManifestResourceStream("base.exe"))
            using (var reader = new BinaryReader(stream))
                app = LoadOverlay(reader.ReadBytes((int)stream.Length));
        }
        app.EntryPoint.Invoke(null,new object[]{args});
    }
}
