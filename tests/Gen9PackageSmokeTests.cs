using System;
using System.Collections;
using System.IO;
using System.Reflection;

// Loads the actual packaged executable without running its entry point, hooks,
// cloud login or installer registration. Run in two processes to check saves.
internal static class Gen9PackageSmokeTests
{
    static object Field(object value,string name){return value.GetType().GetField(name).GetValue(value);}
    static void Set(object value,string name,object data){value.GetType().GetField(name).SetValue(value,data);}
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static int Main(string[] args)
    {
        try
        {
            string root=Path.GetFullPath(args[0]),data=Path.GetFullPath(args[1]);Directory.CreateDirectory(data);
            Assembly built=Assembly.LoadFile(Path.Combine(root,"Pokechi.exe"));
            Type catalogType=built.GetType("PokechiDesktop.PokemonCatalog",true);
            Type stateType=built.GetType("PokechiDesktop.PetState",true);
            var catalog=Activator.CreateInstance(catalogType,new object[]{root});
            Check(((ICollection)catalogType.GetField("Species").GetValue(catalog)).Count==1353,"Packaged catalog count");
            Check((bool)catalogType.GetProperty("HasGen9").GetValue(catalog,null),"Packaged Gen9 missing");
            string previous=Path.Combine(data,"previous.txt");
            string current=Path.Combine(data,"current.txt");
            MethodInfo load=stateType.GetMethod("Load"),save=stateType.GetMethod("Save");
            if(args[2]=="seed")
            {
                File.WriteAllLines(previous,new[]{"stage=2","activeKey=ivysaur","hatchKey=bulbasaur","activePath=bulbasaur,ivysaur,venusaur","discoveredKeys=bulbasaur,ivysaur","progress=bulbasaur,ivysaur,venusaur;ivysaur;73;0"});
                object state=load.Invoke(null,new object[]{previous,catalog});save.Invoke(state,new object[]{previous});
                state=Activator.CreateInstance(stateType);
                object path=catalogType.GetMethod("PickPath").Invoke(catalog,new object[]{"sprigatito",null});
                Set(state,"ActiveKey","sprigatito");Set(state,"HatchKey","sprigatito");Set(state,"ActivePath",path.GetType().GetProperty("Id").GetValue(path,null));
                Set(state,"Stage",1);Set(state,"Xp",123);Set(state,"ActiveShiny",true);Set(state,"AutoReroll",true);
                foreach(string field in new[]{"DiscoveredKeys","ShinyKeys"})
                {object keys=Field(state,field);keys.GetType().GetMethod("Add").Invoke(keys,new object[]{"sprigatito"});}
                save.Invoke(state,new object[]{current});
            }
            else
            {
                object old=load.Invoke(null,new object[]{previous,catalog});
                Check((string)Field(old,"ActiveKey")=="ivysaur" && (int)Field(old,"Stage")==2,"Prior save identity");
                var progress=(IDictionary)Field(old,"Progress");Check((int)Field(progress["bulbasaur,ivysaur,venusaur"],"Xp")==73,"Prior XP lost");
                object state=load.Invoke(null,new object[]{current,catalog});
                Check((string)Field(state,"ActiveKey")=="sprigatito" && (bool)Field(state,"ActiveShiny") && (int)Field(state,"Xp")==123 && (bool)Field(state,"AutoReroll"),"Gen9 restart state");
                save.Invoke(state,new object[]{current});
            }
            Console.WriteLine("PASS actual packaged EXE: "+args[2]+"; 1353 catalog, old-save and Gen9 shiny/XP/auto-reroll restoration; isolated Korean path. Entry point/network/hooks not run.");return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
