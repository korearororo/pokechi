using System;
using System.Collections;
using System.IO;
using System.Reflection;

internal static class LocalBackupSmoke
{
    public static int Main(string[] args)
    {
        var log = Path.Combine(args[1], args[2] + ".log");
        try { Run(args[0], args[1], args[2]); File.WriteAllText(log, "PASS " + args[2]); return 0; }
        catch (Exception error) { File.WriteAllText(log, error.ToString()); return 1; }
    }

    private static void Run(string root, string data, string phase)
    {
        var app = Assembly.LoadFrom(Path.Combine(root, "Pokechi.exe"));
        foreach (var reference in app.GetReferencedAssemblies())
            Check(reference.Name != "System.Net.Http", "HTTP client was packaged");
        Check(app.GetType("PokechiDesktop.CloudApi") == null && app.GetType("PokechiDesktop.CloudAccountWindow") == null &&
            app.GetType("PokechiDesktop.CloudRealtime") == null, "Cloud features were compiled");
        Check(!File.Exists(Path.Combine(root, "pokechi-cloud.json")), "Cloud configuration was packaged");
        Type stateType = app.GetType("PokechiDesktop.PetState", true);
        Type catalogType = app.GetType("PokechiDesktop.PokemonCatalog", true);
        Type backupType = app.GetType("PokechiDesktop.ProgressBackup", true);
        var catalog = Activator.CreateInstance(catalogType, new object[] { root });
        var load = stateType.GetMethod("Load");
        var save = stateType.GetMethod("Save");
        const BindingFlags internalStatic = BindingFlags.Static | BindingFlags.NonPublic;
        var export = backupType.GetMethod("Export", internalStatic);
        var read = backupType.GetMethod("Read", internalStatic);
        var restore = backupType.GetMethod("RestoreLocal", internalStatic);
        string active = Path.Combine(data, "state.txt"), account = Path.Combine(data, "normal.bin.state.txt");
        string portable = Path.Combine(data, "old.pokechi-backup"), rollback = Path.Combine(data, "rollback");
        if (phase == "save")
        {
            Directory.CreateDirectory(data);
            object old = load.Invoke(null, new[] { (object)account, catalog });
            stateType.GetField("Total").SetValue(old, 12345L);
            var key = (string)stateType.GetField("HatchKey").GetValue(old);
            var path = (string)stateType.GetField("ActivePath").GetValue(old);
            stateType.GetField("Stage").SetValue(old, 1);
            stateType.GetField("ActiveKey").SetValue(old, key);
            stateType.GetField("ActiveShiny").SetValue(old, true);
            stateType.GetField("Xp").SetValue(old, 73);
            foreach (string field in new[] { "DiscoveredKeys", "ShinyKeys" })
            {
                var keys = stateType.GetField(field).GetValue(old);
                keys.GetType().GetMethod("Add").Invoke(keys, new object[] { key });
            }
            Type progressType = app.GetType("PokechiDesktop.PokemonProgress", true);
            foreach (bool shiny in new[] { false, true })
            {
                object progress = Activator.CreateInstance(progressType);
                progressType.GetField("Key").SetValue(progress, key);
                progressType.GetField("Xp").SetValue(progress, shiny ? 73 : 42);
                progressType.GetField("IsShiny").SetValue(progress, shiny);
                var colorId = stateType.GetMethod("ColorProgressId").Invoke(null, new object[] { path, shiny });
                ((IDictionary)stateType.GetField("ColorProgress").GetValue(old))[colorId] = progress;
            }
            save.Invoke(old, new object[] { account });
            export.Invoke(null, new[] { portable, old, catalog });
            var current = load.Invoke(null, new[] { (object)active, catalog });
            save.Invoke(current, new object[] { active });
        }
        else if (phase == "import")
        {
            var current = load.Invoke(null, new[] { (object)active, catalog });
            foreach (string source in new[] { account, portable })
            {
                var incoming = read.Invoke(null, new[] { (object)source, catalog });
                restore.Invoke(null, new[] { active, rollback, current, incoming, catalog });
                Verify(stateType, load.Invoke(null, new[] { (object)active, catalog }));
            }
            Check(Directory.GetFiles(rollback, "*.pokechi-backup").Length == 2, "Missing rollback backups");
        }
        else Verify(stateType, load.Invoke(null, new[] { (object)active, catalog }));
    }

    private static void Verify(Type type, object state)
    {
        Check((long)type.GetField("Total").GetValue(state) == 12345L &&
            (int)type.GetField("Xp").GetValue(state) == 73 && (bool)type.GetField("ActiveShiny").GetValue(state), "Growth was lost");
        foreach (string field in new[] { "DiscoveredKeys", "ShinyKeys" })
        {
            var keys = type.GetField(field).GetValue(state);
            Check((bool)keys.GetType().GetMethod("Contains").Invoke(keys,
                new[] { type.GetField("ActiveKey").GetValue(state) }), "Collection was lost");
        }
        var colors = (IDictionary)type.GetField("ColorProgress").GetValue(state);
        foreach (bool shiny in new[] { false, true })
        {
            var key = type.GetMethod("ColorProgressId").Invoke(null, new[] { type.GetField("ActivePath").GetValue(state), (object)shiny });
            var progress = colors[key];
            Check(progress != null && (int)progress.GetType().GetField("Xp").GetValue(progress) == (shiny ? 73 : 42),
                "Color-specific experience was lost");
        }
    }

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
    }
}
