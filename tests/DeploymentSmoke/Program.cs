#nullable enable
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
var lib=Path.GetFullPath(args[1]);
AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
    if(name.Name=="MapChooser.Contract")
        return ctx.LoadFromAssemblyPath(args.Length>2 ? Path.GetFullPath(args[2]) :
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "MapChooser.Contract.dll"));
    var matches=Directory.EnumerateFiles(lib,name.Name+".dll",SearchOption.AllDirectories);
    var p=matches.FirstOrDefault(x=>x.Contains("/net10.0/")&&!x.Contains("/ref/"))??matches.FirstOrDefault(x=>!x.Contains("/ref/"));
    return p is null?null:ctx.LoadFromAssemblyPath(p);
};
var a=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[0]));
var bp=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
foreach(var (tn,mn) in new[]{("MapChooser.Helpers.ExtendManager","ExtendMap"),("MapChooser.Helpers.EndOfMapVoteManager","EndVote"),("MapChooser.MapChooser","OzlinClearCooldownAfterExtension"),("MapChooser.Helpers.ChangeMapManager","OzlinGetScheduledMapName"),("MapChooser.Commands.RtvCommand","Execute"),("MapChooser.Helpers.ChangeMapManager","ChangeMap"),("MapChooser.Helpers.ChangeMapManager","OzlinCheckSwitchDeadline"),("Ozlin.MapChooser.Notice.WorkshopNotice","Poll")}){
    var m=a.GetType(tn,true)!.GetMethod(mn,bp)!;
    RuntimeHelpers.PrepareMethod(m.MethodHandle);
    Console.WriteLine("JIT verified "+m);
}
var t=a.GetType("Ozlin.MapChooser.Notice.WorkshopNotice",true)!;
var n=0;
void Check(bool v,string why){if(!v)throw new Exception(why);n++;}
var v=Activator.CreateInstance(t)!;
object? Call(string name,object? obj,params object?[] x)=>t.GetMethod(name,bp)!.Invoke(obj,x);
void Arm(string id,int gen,long now)=>Call("Arm",v,id,gen,now);
ulong Due(int gen,bool alive,long now)=>(ulong)Call("Due",v,gen,alive,now)!;
bool Downloading(uint f)=>(bool)Call("IsDownloading",null,f)!;
string Text(string? l)=>(string)Call("Message",null,l)!;
Arm("3289746748",7,10000);
Check(Due(7,true,12999)==0,"not before 3s");
Check(Due(7,true,13000)==3289746748,"due at 3s");
Check(Due(7,true,13999)==0,"poll throttle");
Check(Due(7,true,14000)==3289746748,"can wait for real downloading");
Call("Consume",v);Check(Due(7,true,15000)==0,"one message only");
Arm("3289746748",8,10000);Check(Due(9,true,13000)==0&&Due(8,true,14000)==0,"superseded or map change");
Arm("3289746748",10,10000);Check(Due(10,false,13000)==0&&Due(10,true,14000)==0,"canceled");
Arm("de_dust2",11,10000);Check(Due(11,true,13000)==0,"no stock map checks");
Check(Downloading(16)&&Downloading(16|4)&&!Downloading(0)&&!Downloading(4)&&!Downloading(32)&&!Downloading(16|2),"only Steam Downloading, not merely pending/cache/missing/legacy");
Check(Text("schinese").Contains("下载")&&Text("zh-HK").Contains("下載")&&Text("japanese").Contains("ダウンロード")&&Text("koreana").Contains("다운로드"),"four localized variants");
Check(Text("spanish")==Text("english")&&Text((string?)null).Contains("Workshop map"),"English fallback");
string Scheduled(string? map,string? lang)=>(string)Call("ScheduledText",null,"Scheduled.",map,lang)!;
Check(Scheduled(null,"english")=="Scheduled."&&Scheduled("","english")=="Scheduled.","no invented map");
Check(Scheduled("ze_mako_v5","schinese").Contains("下一张地图：[yellow]ze_mako_v5"),"scheduled map shown in Chinese");
Check(Scheduled("workshop/3289746748/ze_mako_v5","spanish").Contains("Next map: [yellow]ze_mako_v5"),"clean map name and English fallback");
Check(Scheduled("[red]unsafe","english")=="Scheduled.","no injected colors");
var st=a.GetType("MapChooser.Dependencies.PluginState",true)!;
var clear=a.GetType("MapChooser.MapChooser",true)!.GetMethod("OzlinClearCooldownAfterExtension",bp)!;
var cooldown=st.GetProperty("RtvCooldownEndTime",bp)!;
var state=RuntimeHelpers.GetUninitializedObject(st);
var keep=RuntimeHelpers.GetUninitializedObject(st);
var deadline=DateTime.Now.AddMinutes(5);
cooldown.SetValue(state,deadline);cooldown.SetValue(keep,deadline);
var next=st.GetProperty("NextMap",bp)!; next.SetValue(state,"ze_boralus");
clear.Invoke(null,[state]);
Check(cooldown.GetValue(state)==null,"successful extension releases RTV cooldown");
Check((DateTime)cooldown.GetValue(keep)! ==deadline,"other state untouched");
Check((string)next.GetValue(state)! =="ze_boralus","helper never changes a scheduled map");
clear.Invoke(null,[state]);
Check(cooldown.GetValue(state)==null,"extension reset is idempotent");

var snapshot = a.GetType("MapChooser.Helpers.CurrentMapSnapshot", true)!;
var guard = a.GetType("MapChooser.MapChooser",true)!.GetMethod("ShouldKeepVoteOnMatchAnnouncement",bp)!;
object Snap(float gameStart, bool warmup = false) =>
    Activator.CreateInstance(snapshot, ["ze_test", "3289746748", 80f, gameStart, true, warmup, false, 2])!;
bool Keep(float previous, object? current) => (bool)guard.Invoke(null,[previous,current])!;
Check(Keep(5f,Snap(5f)), "duplicate match announcement preserves vote");
Check(!Keep(5f,Snap(10f)), "new match is reset");
Check(Keep(5f,Snap(10f,true)), "uncertain map clock preserves state");
Check(Keep(5f,null), "missing snapshot preserves state");
var cm = a.GetType("MapChooser.Helpers.ChangeMapManager",true)!;
var manager = RuntimeHelpers.GetUninitializedObject(cm);
cm.GetField("_state", bp)!.SetValue(manager,state);
var scheduled = cm.GetMethod("OzlinGetScheduledMapName", bp)!;
Check((string?)scheduled.Invoke(manager,[]) == "ze_boralus","scheduled name uses current NextMap");
var policy = a.GetType("MapChooser.Helpers.ExtensionPolicy",true)!;
Check((int)CallFor(policy,"RequiredVotes",3,60)==2,"RTV threshold rounds up");
Check((int)CallFor(policy,"RequiredVotes",3,0)==int.MaxValue,"invalid threshold blocked");
Check((int)CallFor(policy,"ConsumeQuota",-1)==-1,"unlimited extension quota survives");
static object CallFor(Type t,string n,params object[] a) => t.GetMethod(n)!.Invoke(null,a)!;
Console.WriteLine($"PASS {n} checks in target plugin. Live Steam download and client display not simulated.");

int jitted=0, skipped=0;
foreach(var targetType in a.GetTypes())
{
    foreach(var m in targetType.GetMethods(bp|BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(targetType.GetConstructors(bp)))
    {
        if(m.ContainsGenericParameters || m.IsAbstract || m.GetMethodBody() == null){ skipped++; continue; }
        try { RuntimeHelpers.PrepareMethod(m.MethodHandle); jitted++; }
        catch (Exception e) { throw new Exception($"Could not JIT {targetType.FullName}.{m.Name}",e); }
    }
}
Console.WriteLine($"Prepared {jitted} concrete managed methods; skipped {skipped} generic/abstract/unmanaged methods.");
