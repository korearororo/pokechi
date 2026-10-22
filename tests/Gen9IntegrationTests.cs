using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;

namespace PokechiDesktop
{
    internal static class Gen9IntegrationTests
    {
        static int checks;
        static void Check(bool value,string reason) { checks++; if(!value) throw new Exception(reason); }
        static int Main()
        {
            string root=Directory.GetCurrentDirectory();
            string temp=Path.Combine(Path.GetTempPath(),"pokechi-gen9-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var catalog=new PokemonCatalog(root);
                var gen9=catalog.ForGeneration(9).ToArray();
                Check(catalog.HasGen9 && catalog.Species.Count==1379 && gen9.Length==142,"Complete catalog");
                Check(catalog.Species.Select(s=>s.Number).Distinct().Count()==1025,"National species");
                Check(catalog.Species.Where(s=>s.Generation<9).Count()==1237,"Prior catalog plus approved battle forms");
                Check(gen9.All(s=>s.Region=="paldea"),"Region split");
                Check(catalog.Species.Select(s=>s.Name).Distinct().Count()==1379,"Unique Korean labels");
                Check(catalog.Get("ursaluna_bloodmoon").Tier==0,"Bloodmoon must be independent");
                foreach(string key in new[]{"annihilape","kingambit","hydrapple"})
                    Check(catalog.Get(key).Tier==2 && catalog.PickPath(key,null).Keys.Length==3,"Earlier full ancestry "+key);
                Check(catalog.Get("koraidon_limited_build")==null && catalog.Get("miraidon_low_power_mode")==null,"User base-only legendary scope");
                var expected=File.ReadAllLines(Path.Combine(root,"research/gen5-9-sprites/gen9-scope.csv")).Skip(1)
                    .Select(line=>line.Split(',')).Where(f=>f[0]=="include").ToArray();
                foreach(var fields in expected)
                {
                    var species=catalog.Get(fields[10]);
                    Check(species!=null && species.Number==int.Parse(fields[1]) && species.Name==fields[11]+(fields[12]==""?"":" ("+fields[12]+")"),"Scope identity: "+fields[10]);
                    Check(species.Types.SequenceEqual(fields[15]==""?new[]{fields[14]}:new[]{fields[14],fields[15]}) && species.Rarity==fields[16],"Scope types/rarity: "+species.Key);
                }
                foreach(string line in File.ReadAllLines(Path.Combine(root,"research/gen5-9-sprites/gen9-evolution-edges.csv")).Skip(1))
                {
                    string[] edge=line.Split(',');
                    Check(catalog.Paths.Any(p=>p.IndexOf(edge[0])>=0 && p.IndexOf(edge[1])==p.IndexOf(edge[0])+1),"Missing regional edge "+line);
                }
                foreach(string generation in new[]{"5","6","7","8"})
                foreach(string line in File.ReadAllLines(Path.Combine(root,"assets/pokemon-gen"+generation+"-paths.csv")).Skip(1))
                    Check(catalog.GetPath(string.Join(",",line.Split(',').Where(k=>k!="")))!=null,"Old saved path lost: "+line);
                var all=new HashSet<string>(catalog.Species.Select(s=>s.Key),StringComparer.OrdinalIgnoreCase);
                foreach(var species in gen9)
                {
                    var remaining=new HashSet<string>(all,StringComparer.OrdinalIgnoreCase);remaining.Remove(species.Key);
                    bool shiny;
                    Check(catalog.Draw(remaining).Key==species.Key,"Normal draw "+species.Key);
                    Check(catalog.Draw(all,remaining,out shiny).Key==species.Key && shiny,"Shiny draw "+species.Key);
                    Check(catalog.GetPath(catalog.PickPath(species.Key,null).Id)!=null,"Selection path "+species.Key);
                    foreach(bool color in new[]{false,true})
                    {
                        foreach(bool walk in new[]{false,true})
                        foreach(int direction in new[]{-1,1})
                            Check(File.Exists(catalog.Sprite(species.Key,walk,color,direction)),"Sprite routing "+species.Key);
                        Check(catalog.HasNativeLeft(species.Key,color),"Native left "+species.Key);
                        EvolutionPath path=catalog.PickPath(species.Key,null);
                        var state=new PetState {ActiveKey=species.Key,HatchKey=path.Keys[0],ActivePath=path.Id,
                            Stage=path.IndexOf(species.Key)+1,ActiveShiny=color,AutoReroll=true,Xp=17};
                        state.DiscoveredKeys.Add(species.Key);if(color)state.ShinyKeys.Add(species.Key);
                        state.ColorProgress[PetState.ColorProgressId(path.Id,color)]=new PokemonProgress{Key=species.Key,Xp=17,IsShiny=color};
                        string save=Path.Combine(temp,"state.txt");state.Save(save);
                        var restored=PetState.Load(save,catalog);
                        Check(restored.ActiveKey==species.Key && restored.ActivePath==path.Id && restored.ActiveShiny==color && restored.AutoReroll &&
                            restored.Xp==17 && restored.ColorProgress[PetState.ColorProgressId(path.Id,color)].Xp==17,"Restart/color XP "+species.Key);
                        var cloud=CloudProgress.Capture(restored,catalog);
                        var parsed=CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(cloud),catalog,"normal");
                        Check(parsed.Discovered.Contains(species.Key) && parsed.Shiny.Contains(species.Key)==color &&
                            parsed.Experience[CloudProgress.ProgressId(path.Id,species.Key,color,false)]==17,"Cloud identity/color XP "+species.Key);
                        var other=new PetState{ActiveKey=species.Key,ActivePath=path.Id,Stage=restored.Stage,ActiveShiny=color};
                        CloudStateBridge.Apply(other,parsed,catalog);CloudStateBridge.RestoreSelection(other,parsed,catalog);
                        Check(other.DiscoveredKeys.Contains(species.Key) && other.ShinyKeys.Contains(species.Key)==color &&
                            other.Xp==(other.Stage>=path.Keys.Length?0:17),"Cloud restore XP cap "+species.Key);
                        bool modeRejected=false;
                        try {CloudSyncProtocol.Parse(CloudSyncProtocol.Serialize(cloud),catalog,"gen5-test");}
                        catch(InvalidDataException){modeRejected=true;}
                        Check(modeRejected,"Gen9 entered gen5 test account");
                    }
                }
                // Full exhaustion proves minimum evolution tier selection independently
                // for normal and shiny inventories, rather than relying on lucky rolls.
                foreach(bool color in new[]{false,true})
                {
                    var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    int last=-1;
                    for(int i=0;i<catalog.Species.Count;i++)
                    {
                        bool drawnShiny;
                        var next=color?catalog.Draw(all,found,out drawnShiny):catalog.Draw(found);
                        Check(next!=null && (next.Tier>=last || color && next.Key=="arceus_legend" && found.Count==catalog.Species.Count-1) && found.Add(next.Key),"Tier order/exhaustion");last=next.Tier;
                    }
                }
                var weights=(int[])typeof(PokemonCatalog).GetField("EggWeights",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
                Check(weights.SequenceEqual(new[]{900,50,45,5}) && PokemonCatalog.ShinyOdds==20,"Existing egg weights");
                var empty=new HashSet<string>();var buckets=new int[4];
                for(int i=0;i<25000;i++){bool shiny;var next=catalog.Draw(empty,empty,out shiny);buckets[(shiny?2:0)+(next.IsRare?1:0)]++;}
                double[] target={.9,.05,.045,.005};
                for(int i=0;i<4;i++)Check(Math.Abs(buckets[i]-25000*target[i])<7*Math.Sqrt(25000*target[i]*(1-target[i])),"Egg sampling bucket "+i);
                string prior=Path.Combine(temp,"prior.txt");
                File.WriteAllLines(prior,new[]{"stage=2","activeKey=ivysaur","hatchKey=bulbasaur","activePath=bulbasaur,ivysaur,venusaur","discoveredKeys=bulbasaur,ivysaur","progress=bulbasaur,ivysaur,venusaur;ivysaur;73;0"});
                var old=PetState.Load(prior,catalog);Check(old.ActiveKey=="ivysaur" && old.Progress[old.ActivePath].Xp==73,"Old save preserved");
                // Reflection only alters this isolated in-memory catalog, never mode files.
                typeof(PokemonCatalog).GetProperty("Gen5Only").GetSetMethod(true).Invoke(catalog,new object[]{true});
                Check(catalog.AvailableSpecies.Count()==178 && !catalog.ForGeneration(9).Any(),"Gen5-only filter");
                Console.WriteLine("PASS Gen9 integration: "+checks+" checks; 142 identities, 284 color save/cloud protocol restores, 53 original edges; isolated data only. Cloud server/network and visible UI not exercised.");
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{foreach(string file in Directory.GetFiles(temp))File.Delete(file);Directory.Delete(temp);}
        }
    }
}
