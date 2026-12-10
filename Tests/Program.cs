using WillowValley.Core;

static void Check(bool condition,string label)
{
    if(!condition)throw new Exception("FAIL: "+label);
}
// Audio is presentation-only: bounded events, drain once, no save pollution.
var soundBuffer=new SoundBuffer();
for(int i=0;i<SoundBuffer.Limit+10;i++)soundBuffer.Emit(new SoundEvent(SoundKind.Axe,new Cell(1,2),i));
var soundBatch=soundBuffer.Drain();
Check(soundBatch.Length==SoundBuffer.Limit&&soundBatch[0].Tick==10,"bounded audio queue drops oldest");
Check(soundBuffer.Drain().Length==0,"drain clears audio queue");
var soundWorld=World.Create(42);soundWorld.Tick=72+34;soundWorld.CurrentWeather=Weather.Clear;
var woodWorker=soundWorld.People.First();int grove=Array.FindIndex(soundWorld.Tiles,t=>t==Terrain.Forest);
woodWorker.Position=woodWorker.Previous=new Cell(grove%World.Width,grove/World.Width);
woodWorker.Action=Activity.GatherWood;woodWorker.Path.Clear();woodWorker.PathIndex=0;woodWorker.Wait=3;
soundWorld.Step();var beforeAudio=soundWorld.ToJson();var workSounds=soundWorld.DrainSounds();
Check(workSounds.Any(e=>e.Kind==SoundKind.Axe&&e.Position==woodWorker.Position),"wood gathering emits positional sound");
Check(soundWorld.ToJson()==beforeAudio&&soundWorld.DrainSounds().Length==0,"draining does not change world save");
Check(World.FromJson(beforeAudio).DrainSounds().Length==0,"loaded world has no old sounds");
// Social interactions and goals must be actual state transitions, not UI effects.
var socialWorld=World.Create(43);socialWorld.Tick=72+34;socialWorld.CurrentWeather=Weather.Clear;
var socialVillage=socialWorld.Villages[0];var pair=socialWorld.People.Where(p=>p.Village==0).Take(2).ToArray();
var listener=pair[0];var speaker=pair[1];
foreach(var participant in socialWorld.People)
{
    participant.Action=Activity.Rest;participant.Position=participant.Previous=participant.Home;participant.Path.Clear();participant.PathIndex=0;participant.Wait=0;
}
foreach(var participant in pair)
{
    participant.Action=Activity.Social;participant.Position=participant.Previous=socialVillage.Center;participant.Path.Clear();participant.PathIndex=0;participant.Wait=5;
    participant.Goal=LifeGoal.MakeFriends;participant.GoalProgress=0;participant.SocialNeed=70;
}
socialWorld.Step();
Check(socialWorld.TotalConversations==1&&socialWorld.Conversations.Count==1,"one exchange, no double counting");
var firstTalk=socialWorld.Conversations[0];
Check(firstTalk.SpeakerId==speaker.Id&&firstTalk.ListenerId==listener.Id&&firstTalk.Topic==TalkTopic.Greeting,"two known nearby participants and greeting");
Check(pair.All(p=>p.Action==Activity.Chat&&p.GoalProgress==1&&p.SocialNeed<70),"both pause, satisfy social need and advance goal");
Check(speaker.Friends[listener.Id]==12&&listener.Friends[speaker.Id]==12,"mutual relationship");
Check(pair.All(p=>p.Memories.Any(m=>m.Text.Contains("Познакомился"))),"remember meeting");
var socialSave=World.FromJson(socialWorld.ToJson());
Check(socialSave.ToJson()==socialWorld.ToJson(),"conversation and goal JSON round trip");
for(int i=0;i<8;i++){socialWorld.Step();socialSave.Step();}
Check(socialWorld.TotalConversations==1&&socialWorld.ToJson()==socialSave.ToJson(),"cooldown and deterministic mid-chat reload");
Check(SocialLife.ChooseTopic(speaker,listener,socialVillage,socialWorld.Day,2,Weather.Rain,12,10,12)==TalkTopic.Rain,"rain changes dialogue topic");
Check(SocialLife.ChooseTopic(speaker,listener,socialVillage,socialWorld.Day,3,Weather.Snow,-3,10,12)==TalkTopic.Cold,"cold changes dialogue topic");
var outgoing=new Person{Trait="общительный",SocialNeed=70};var quiet=new Person{Trait="спокойный",SocialNeed=70};
Check(SocialLife.SocialChance(outgoing)>SocialLife.SocialChance(quiet),"personality changes decision weight");
Check(SocialLife.ChooseGoal(outgoing)==LifeGoal.MakeFriends&&SocialLife.ChooseGoal(new Person{Trait="бережливый"})==LifeGoal.HelpVillage,"personality changes goals");
foreach(var topic in Enum.GetValues<TalkTopic>())for(int i=0;i<2;i++)
{
    var text=SocialLife.Exchange(topic,i);Check(text.Line.Length>0&&text.Reply.Length>0,"complete two-turn topic "+topic);
}
// Additive v3 saves without social fields receive safe defaults.
var legacyNode=System.Text.Json.Nodes.JsonNode.Parse(World.Create(7).ToJson())!.AsObject();
legacyNode.Remove("Conversations");legacyNode.Remove("TotalConversations");
foreach(var node in legacyNode["People"]!.AsArray())foreach(var key in new[]{"SocialNeed","LastConversationTick","Goal","GoalProgress","GoalCompleted"})node!.AsObject().Remove(key);
var migrated=World.FromJson(legacyNode.ToJsonString());Check(migrated.Conversations.Count==0&&migrated.People.All(p=>p.SocialNeed==15&&p.Goal==LifeGoal.None),"older v3 save defaults");
// Climate regressions and deterministic environment-dependent decisions.
var summer=Climate.Sample(42,12*72+63,Weather.Clear);
var autumn=Climate.Sample(42,24*72+52,Weather.Clear);
var winter=Climate.Sample(42,36*72+36,Weather.Clear);
Check(summer.Light.B>summer.Light.G,"summer pink sunset");
Check(autumn.Light.G>autumn.Light.B,"autumn amber sunset");
Check(winter.Temperature<summer.Temperature,"winter is colder");
Check(Climate.LocalTemperature(summer,Terrain.Forest,false)<Climate.LocalTemperature(summer,Terrain.Meadow,false),"forest shade in summer");
Check(Climate.CropYield(1,.8,24)>Climate.CropYield(3,.8,-5),"seasonal productivity");
Check(Climate.CropYield(1,.9,24)>Climate.CropYield(1,.1,24),"soil moisture changes productivity");
Check(Climate.BadTravel(Weather.Storm,0)&&!Climate.BadTravel(Weather.Clear,0),"weather travel policy");
var front=World.Create(27);front.CurrentWeather=Weather.Storm;front.Tick=72+33;
var resident=front.People.First();resident.Exposure=75;resident.Action=Activity.Trade;resident.TradeVillage=1;resident.Cargo=3;resident.CargoType=Resource.Food;
front.Step();Check(resident.Action==Activity.Shelter&&resident.TradeVillage==-1&&resident.Cargo==3,"storm cancels trip without losing cargo");
Check(front.GroundWetness>.15,"rain wets ground");
var winterWorld=World.Create(27);winterWorld.Tick=36*72+30;winterWorld.CurrentWeather=Weather.Snow;winterWorld.Step();Check(winterWorld.SnowCover>0,"snow accumulates");
for(int t=0;t<72*48;t+=18)
{
    var a=Climate.WeatherAt(24,t);Check(a==Climate.WeatherAt(24,t),"repeatable fronts");
    if(t<72*36)Check(a!=Weather.Snow,"snow confined to winter");
}
foreach(int seed in new[]{0,17,24017,-741})
{
    var w=World.Create(seed);w.Validate();Check(w.People.Count==30,"initial population");
    foreach(var a in w.Villages)foreach(var b in w.Villages)
    {
        var route=w.Route(a.Center,b.Center);Check(route!=null,"villages connected");
        var prev=a.Center;foreach(var c in route!){Check(w.Walkable(c)&&prev.Distance(c)==1,"valid A* path");prev=c;}
        Check(prev==b.Center,"route reaches target");
    }
    string initial=w.ToJson();Check(initial==World.Create(seed).ToJson(),"deterministic generation");
    for(int i=0;i<72*100;i++)
    {
        w.Step();if(i%72==0)w.Validate();
    }
    w.Validate();Check(w.Conversations.Count<=SocialLife.HistoryLimit,"social history bounded");Check(w.People.Count>0,"population survives 100 days");Check(w.People.Count==30+w.Births-w.Deaths,"demographic accounting");
    var loaded=World.FromJson(w.ToJson());Check(loaded.ToJson()==w.ToJson(),"JSON round trip");
    for(int i=0;i<72*8;i++){w.Step();loaded.Step();}
    Check(w.ToJson()==loaded.ToJson(),"deterministic continuation after reload");
    Console.WriteLine($"Seed {seed}: day {w.Day}, population {w.People.Count}, births {w.Births}, deaths {w.Deaths}, buildings {w.BuildingCount}, trades {w.Trades}, era {w.Era}");
}
try{World.FromJson("{\"Version\":2}");throw new Exception("old save accepted");}catch(InvalidDataException){}

// Construction is a persisted project rather than a completed building on day one.
var buildWorld=World.Create(117);
buildWorld.Tick=72+33;buildWorld.CurrentWeather=Weather.Clear;
var bv=buildWorld.Villages[0];int initialCapacity=bv.Capacity,initialBuildings=buildWorld.BuildingCount;
var freeCell=Enumerable.Range(0,World.Width*World.Height).Select(i=>new Cell(i%World.Width,i/World.Width))
    .First(c=>buildWorld.Tile(c)==Terrain.Meadow&&c.Distance(bv.Center)>=3&&c.Distance(bv.Center)<=6&&!buildWorld.Villages.SelectMany(v=>v.Buildings).Any(b=>b.Cell==c));
var cost=ConstructionSite.Cost(BuildingKind.House);
bv.Add(Resource.Wood,-cost.Wood);bv.Add(Resource.Stone,-cost.Stone);
bv.Construction=new ConstructionSite{Cell=freeCell,Kind=BuildingKind.House,StartedDay=buildWorld.Day,WorkDone=22};
foreach(var p in buildWorld.People){p.Action=Activity.Rest;p.Position=p.Previous=p.Home;p.Path.Clear();p.PathIndex=0;p.Wait=0;}
var builder=buildWorld.People.First(p=>p.Village==0&&p.Job==Job.Mason);
builder.Position=builder.Previous=freeCell;builder.Action=Activity.Build;builder.Wait=2;
Check(bv.Capacity==initialCapacity&&buildWorld.BuildingCount==initialBuildings,"unfinished project has no housing capacity");
Check(bv.Construction.Stage==2,"roof stage");
var buildCopy=World.FromJson(buildWorld.ToJson());
buildWorld.Step();buildCopy.Step();
Check(bv.Construction?.WorkDone==23&&bv.Capacity==initialCapacity,"one genuine construction work unit");
Check(buildWorld.ToJson()==buildCopy.ToJson(),"mid-build save resumes identically");
Check(buildWorld.DrainSounds().Any(e=>e.Kind==SoundKind.Build&&e.Position==freeCell),"construction work sound at site");
builder.Wait=2;buildWorld.Step();
Check(bv.Construction==null&&bv.Capacity==initialCapacity+4&&buildWorld.BuildingCount==initialBuildings+1,"house added only on final work unit");
Check(bv.Buildings.Count(b=>b.Cell==freeCell)==1,"no duplicate house");buildWorld.Validate();
Check(!ConstructionSite.SafeWeather(Weather.Storm,Climate.Sample(117,72+33,Weather.Storm),0),"storm pauses construction");
Check(!ConstructionSite.SafeWeather(Weather.Clear,Climate.Sample(117,72+1,Weather.Clear),0),"night pauses construction");
var buildLegacy=System.Text.Json.Nodes.JsonNode.Parse(World.Create(8).ToJson())!.AsObject();
foreach(var v in buildLegacy["Villages"]!.AsArray())v!.AsObject().Remove("Construction");
Check(World.FromJson(buildLegacy.ToJsonString()).Villages.All(v=>v.Construction==null),"legacy villages default to no construction");
Console.WriteLine("Construction checks completed.");
// Automatic daily funding reserves materials exactly once, without creating capacity.
var funding=World.Create(91);var fv=funding.Villages[0];
var oldHouses=fv.Buildings.Where(b=>b.Kind==BuildingKind.House).Skip(1).ToList();
foreach(var b in oldHouses)fv.Buildings.Remove(b);
foreach(var p in funding.People){p.Action=Activity.Rest;p.Path.Clear();p.PathIndex=0;p.Wait=0;}
funding.Tick=71;double woodBefore=fv.Get(Resource.Wood),stoneBefore=fv.Get(Resource.Stone);int countBefore=funding.BuildingCount;
funding.Step();
Check(fv.Construction?.Kind==BuildingKind.House&&funding.BuildingCount==countBefore,"daily planner funds a real project");
Check(Math.Abs(fv.Get(Resource.Wood)-(woodBefore-cost.Wood)*.994)<1e-6&&Math.Abs(fv.Get(Resource.Stone)-(stoneBefore-cost.Stone)*.997)<1e-6,"materials paid once before storage losses");
Check(fv.Capacity==4,"construction does not inflate housing");
Console.WriteLine("Core checks completed.");

// Foot traffic is persistent and bounded, and only actual cardinal steps wear a trail.
var trailWorld=World.Create(52);
var trailA=trailWorld.Villages[0].Center;var trailB=new Cell(trailA.X+1,trailA.Y);
int trailIndex=Footpaths.EdgeIndex(trailA,trailB);
Check(trailIndex==Footpaths.EdgeIndex(trailB,trailA)&&trailIndex>=0,"bidirectional steps share one edge");
Check(Footpaths.EdgeIndex(trailA,new Cell(trailA.X+1,trailA.Y+1))==-1,"diagonal edge rejected");
foreach(var p in trailWorld.People){p.Action=Activity.Rest;p.Path.Clear();p.PathIndex=0;p.Wait=0;}
var walker=trailWorld.People.First();walker.Position=walker.Previous=trailA;walker.Path.Add(trailB);walker.Action=Activity.Stroll;
trailWorld.Tick=33;trailWorld.CurrentWeather=Weather.Clear;trailWorld.Step();
Check(walker.Position==trailB&&trailWorld.TrailWear[trailIndex]==1,"a real step wears exactly its edge");
trailWorld.RecordFootstep(trailB,trailA);Check(trailWorld.TrailRevision==0,"invisible wear does not trigger redraw");
trailWorld.RecordFootstep(trailA,trailB);Check(trailWorld.TrailRevision==1&&Footpaths.Level(trailWorld.TrailWear[trailIndex])==1,"visible threshold triggers redraw");
for(int i=0;i<100;i++)trailWorld.RecordFootstep(trailA,trailB);
Check(trailWorld.TrailWear[trailIndex]==Footpaths.MaxWear&&Footpaths.Level(trailWorld.TrailWear[trailIndex])==3,"wear saturates");
var trailCopy=World.FromJson(trailWorld.ToJson());Check(trailCopy.TrailWear.SequenceEqual(trailWorld.TrailWear),"trail JSON round trip");
Check(Footpaths.Decay(trailCopy.TrailWear,48)&&trailCopy.VisibleTrails==0,"unused paths regrow");
var oldTrail=System.Text.Json.Nodes.JsonNode.Parse(trailWorld.ToJson())!.AsObject();oldTrail.Remove("TrailWear");Check(World.FromJson(oldTrail.ToJsonString()).VisibleTrails==0,"legacy save has empty trail map");
int waterIndex=Array.FindIndex(trailWorld.Tiles,t=>t==Terrain.Water);var waterCell=new Cell(waterIndex%World.Width,waterIndex/World.Width);var waterNeighbor=new Cell(waterCell.X+1,waterCell.Y);
Check(!Footpaths.CanWear(trailWorld,waterCell,waterNeighbor),"no trails through water");
var details=VillageDetails.Create(trailWorld).ToArray();var rngBefore=trailWorld.RandomState;Check(details.SequenceEqual(VillageDetails.Create(trailWorld))&&trailWorld.RandomState==rngBefore,"deterministic decor without random consumption");
Check(details.Any(d=>d.Kind==DetailKind.Lantern)&&details.Any(d=>d.Kind==DetailKind.Well),"public areas have details");
for(int variant=0;variant<4;variant++)
{
    var plots=VillageDetails.InitialPlots(variant,52).ToArray();Check(plots.Length==9,"nine initial plots");
    for(int i=0;i<plots.Length;i++)for(int j=i+1;j<plots.Length;j++)Check(Math.Abs(plots[i].X-plots[j].X)>=2||Math.Abs(plots[i].Y-plots[j].Y)>=2,"plot spacing");
}
Console.WriteLine("Footpaths and village details checks completed.");
int bridgeIndex=Array.FindIndex(trailWorld.Tiles,t=>t==Terrain.Bridge);
var bridgeCell=new Cell(bridgeIndex%World.Width,bridgeIndex/World.Width);
Check(!Footpaths.CanWear(trailWorld,bridgeCell,new Cell(bridgeCell.X+1,bridgeCell.Y)),"bridges retain their surface");
trailCopy.TrailWear[trailIndex]=49;
Check(!Footpaths.Valid(trailCopy),"invalid wear rejected");

// v0.6: fauna, seasonal recovery and work actions are saved in the deterministic core.
var nature=World.Create(24017);nature.Validate();
Check(nature.Animals.Count>=18&&nature.Animals.Count(a=>a.Village>=0)==18,"initial livestock");
Check(nature.Animals.Any(a=>a.Species==Species.Deer)&&nature.MigratingBirds>0,"wildlife and birds initially present");
Check(nature.Animals.All(a=>nature.Walkable(a.Position)),"animals begin on land");
Check(nature.ToJson()==World.Create(24017).ToJson(),"ecology initialization is deterministic");
Check(World.ForestRegrowth(0,.8,20,3)>World.ForestRegrowth(3,.8,20,3),"spring trees grow faster than winter trees");
Check(World.ForestRegrowth(0,.1,20,3)<World.ForestRegrowth(0,.8,20,3),"drought slows forest recovery");
Check(World.ForestRegrowth(0,.8,64,3)==65&&World.ForestRegrowth(0,.8,8,3)==9,"bounded biomass and slow saplings");
// Force a completed fishing task on an actual shore. Stock must leave water, not appear from nothing.
var fishing=World.Create(24017);fishing.Tick=72+34;fishing.CurrentWeather=Weather.Clear;
var shoreCell=Enumerable.Range(0,World.Width*World.Height).Select(i=>new Cell(i%World.Width,i/World.Width))
    .First(c=>fishing.Walkable(c)&&fishing.Tile(c)!=Terrain.Bridge&&new[]{new Cell(c.X+1,c.Y),new Cell(c.X-1,c.Y),new Cell(c.X,c.Y+1),new Cell(c.X,c.Y-1)}.Any(q=>fishing.Inside(q)&&fishing.Tile(q)==Terrain.Water));
foreach(var p in fishing.People){p.Action=Activity.Rest;p.Path.Clear();p.PathIndex=0;p.Wait=0;}
var fisherman=fishing.People.First();fisherman.Position=fisherman.Previous=shoreCell;fisherman.Action=Activity.Fish;fisherman.Wait=6;
int initialFish=fishing.FishRemaining;fishing.Step();
Check(fisherman.Cargo>0&&fisherman.CargoType==Resource.Food&&fishing.FishRemaining==initialFish-fisherman.Cargo&&fishing.FishCaught==fisherman.Cargo,"fishing transfers finite fish stock to cargo");
Check(fishing.DrainSounds().Any(s=>s.Kind==SoundKind.Fish&&s.Position==shoreCell),"fishing sound at shore");
var herding=World.Create(24017);herding.Tick=72+34;herding.CurrentWeather=Weather.Clear;
foreach(var p in herding.People){p.Action=Activity.Rest;p.Path.Clear();p.PathIndex=0;p.Wait=0;}
var caretaker=herding.People.First();var herdVillage=herding.Villages[caretaker.Village];var flock=herding.Animals.Where(a=>a.Village==herdVillage.Id).ToArray();
foreach(var a in flock)a.Hunger=50;
caretaker.Position=caretaker.Previous=flock[0].Home;caretaker.Action=Activity.TendAnimals;caretaker.Wait=4;
int eggsBefore=flock.Where(a=>a.Species==Species.Hen).Sum(a=>a.Products);double feedBefore=herdVillage.Get(Resource.Food);herding.Step();
Check(caretaker.Cargo>0&&caretaker.CargoType==Resource.Food&&flock.Where(a=>a.Species==Species.Hen).Sum(a=>a.Products)==eggsBefore-caretaker.Cargo,"eggs collected once into cargo");
Check(herdVillage.Get(Resource.Food)<feedBefore&&flock.All(a=>a.Hunger<50),"feeding uses village stock and reduces hunger");
// In winter, birds migrate without being counted as deaths; return on spring day 1.
var migration=World.Create(24017);migration.Tick=36*72-1;migration.Step();
Check(migration.MigratingBirds==0,"winter migration");
migration.Tick=48*72-1;migration.Step();Check(migration.MigratingBirds>0,"spring return");
// Save exact continuation and legacy migration (including old v0.5.1 world).
for(int t=0;t<72*12;t++)nature.Step();nature.Validate();var natureCopy=World.FromJson(nature.ToJson());
for(int t=0;t<72*3;t++){nature.Step();natureCopy.Step();}
Check(nature.ToJson()==natureCopy.ToJson(),"ecology save continuation");
var beforeNature=System.Text.Json.Nodes.JsonNode.Parse(World.Create(24017).ToJson())!.AsObject();
foreach(var key in new[]{"NatureInitialized","NatureRandomState","NextAnimalId","Animals","Pasture","FishStocks","AnimalBirths","AnimalDeaths","FishCaught","LivestockProducts"})beforeNature.Remove(key);
var oldNature=World.FromJson(beforeNature.ToJsonString());Check(oldNature.NatureInitialized&&oldNature.Animals.Count(a=>a.Village>=0)==18,"old save initializes fauna");
var invalidNature=World.Create(24017);invalidNature.Animals[0].Position=new Cell(-1,0);
try{invalidNature.Validate();throw new Exception("invalid animal accepted");}catch(InvalidDataException){}
Console.WriteLine("Ecology checks completed.");

// Release candidate: recovery must not destroy the last known-good snapshot.
string saveDir=Path.Combine(Path.GetTempPath(),"WillowValley-check-"+Guid.NewGuid().ToString("N"));
try
{
    var recovery=World.Create(42);string path=Path.Combine(saveDir,"world.json");
    recovery.Save(path);string first=recovery.ToJson();
    for(int t=0;t<72;t++)recovery.Step();recovery.Save(path);string second=recovery.ToJson();
    Check(World.Load(path).ToJson()==second&&World.Load(path+".bak").ToJson()==first,"previous good snapshot retained");
    File.WriteAllText(path,"{broken");
    var recoveredWorld=World.LoadRecovering(path,out bool recovered);
    Check(recovered&&recoveredWorld.ToJson()==first,"broken primary falls back to last good snapshot");
    recoveredWorld.Save(path);
    Check(World.Load(path).ToJson()==first&&World.Load(path+".bak").ToJson()==first,"recovery preserves valid backup");
    Check(Directory.GetFiles(saveDir,"*.invalid-*").Length==1,"corrupt original quarantined");
}
finally{if(Directory.Exists(saveDir))Directory.Delete(saveDir,true);}
Console.WriteLine("Release save-recovery checks completed.");

// v0.6.3: explicit null and malformed numeric enum data must fail before
// a legacy migration or a game tick can index arrays and dereference lists.
static void RejectMalformed(Action<System.Text.Json.Nodes.JsonObject> mutate,string description)
{
    var node=System.Text.Json.Nodes.JsonNode.Parse(World.Create(63).ToJson())!.AsObject();
    mutate(node);
    try { World.FromJson(node.ToJsonString()); }
    catch(InvalidDataException) { return; }
    throw new Exception("FAIL: accepted corrupt save: "+description);
}
RejectMalformed(n=>n["Tiles"]=null,"null terrain");
RejectMalformed(n=>n["People"]!.AsArray()[0]=null,"null resident");
RejectMalformed(n=>n["People"]![0]!["Path"]=null,"null navigation path");
RejectMalformed(n=>n["People"]![0]!["Memories"]=null,"null memories");
RejectMalformed(n=>n["People"]![0]!["Friends"]=null,"null relationships");
RejectMalformed(n=>n["People"]![0]!["CargoType"]=99,"unknown cargo resource");
RejectMalformed(n=>n["People"]![0]!["Job"]=99,"unknown profession");
RejectMalformed(n=>n["People"]![0]!["Take"]=99,"unknown trade resource");
RejectMalformed(n=>n["People"]![0]!["Health"]=101,"out-of-range health");
RejectMalformed(n=>n["People"]![0]!["Energy"]=-1,"negative energy");
RejectMalformed(n=>n["Animals"]!.AsArray()[0]=null,"null animal");
RejectMalformed(n=>n["Events"]!.AsArray()[0]=null,"null journal event");
RejectMalformed(n=>n["Villages"]![0]!["Buildings"]![0]!["Kind"]=99,"unknown building");
RejectMalformed(n=>{n.Remove("NatureInitialized");n["Villages"]!.AsArray()[0]=null;},"malformed world before legacy migration");
RejectMalformed(n=>{n.Remove("NatureInitialized");n["Pasture"]=null;},"malformed pasture before legacy migration");
var cleanSnapshot=World.Create(63).ToJson();
Check(World.FromJson(cleanSnapshot).ToJson()==cleanSnapshot,"strong validation preserves legitimate snapshots");
string largeSave=Path.Combine(Path.GetTempPath(),"wv-large-"+Guid.NewGuid().ToString("N"));
try
{
    using(var file=File.Create(largeSave))file.SetLength((long)World.MaxSaveBytes+1);
    try{World.Load(largeSave);throw new Exception("FAIL: oversized save accepted");}catch(InvalidDataException){}
}
finally{File.Delete(largeSave);}
Console.WriteLine("Malformed-save regression checks completed.");

// A zero-health resident must not heal before the death transition.
var deathWorld=World.Create(912);
var dyingResident=deathWorld.People[0];
var survivingPartner=deathWorld.People[1];
dyingResident.Partner=survivingPartner.Id; survivingPartner.Partner=dyingResident.Id;
dyingResident.Health=0; dyingResident.Hunger=0; dyingResident.Energy=100;
int initialDeaths=deathWorld.Deaths;
deathWorld.Step();
Check(!deathWorld.People.Any(p=>p.Id==dyingResident.Id)&&deathWorld.Deaths==initialDeaths+1,"zero health cannot resurrect");
Check(survivingPartner.Partner==-1,"death clears partner link");
Console.WriteLine("Setup preview regression checks completed.");

// Food must not be conjured from nowhere, nor remain unusable in a hungry
// resident's inventory while the village pantry is empty.
var shortage=World.Create(42);shortage.Tick=72+33;shortage.CurrentWeather=Weather.Clear;
var hungry=shortage.People.First(p=>p.Job==Job.Farmer);var hungryVillage=shortage.Villages[hungry.Village];
foreach(var p in shortage.People){p.Action=Activity.Rest;p.Position=p.Previous=p.Home;p.Path.Clear();p.PathIndex=0;p.Wait=0;p.Hunger=0;}
hungryVillage.Stock[(int)Resource.Food]=0;
hungry.Hunger=65;hungry.Energy=90;hungry.Exposure=0;hungry.Action=Activity.Idle;hungry.Cargo=0;
shortage.Step();Check(hungry.Action==Activity.Farm,"hungry adult seeks food when pantry is empty");
hungry.Action=Activity.Idle;hungry.Path.Clear();hungry.PathIndex=0;hungry.Wait=0;hungry.CargoType=Resource.Food;hungry.Cargo=5;
shortage.Step();Check(hungry.Action==Activity.Deliver&&hungry.Cargo==5,"hungry carrier prioritizes food delivery");
hungry.Action=Activity.Rest;hungry.Position=hungry.Previous=hungry.Home;hungry.Path.Clear();hungry.PathIndex=0;hungry.Wait=6;hungry.Hunger=70;
shortage.Step();Check(hungry.Cargo==4&&hungry.Hunger<10&&hungryVillage.Get(Resource.Food)==0,"rest consumes exactly one edible cargo unit");
hungry.Action=Activity.Rest;hungry.Wait=6;hungry.Hunger=70;hungry.CargoType=Resource.Wood;hungry.Cargo=4;
shortage.Step();Check(hungry.Cargo==4&&hungry.Hunger>70,"non-food cargo cannot be eaten");
hungry.Action=Activity.Idle;hungry.Path.Clear();hungry.PathIndex=0;hungry.Wait=0;hungry.Hunger=70;
shortage.CurrentWeather=Weather.Clear;shortage.Step();
Check(hungry.Action==Activity.Deliver&&hungry.Cargo==4,"non-food cargo does not block emergency delivery");
hungry.Action=Activity.Idle;hungry.Path.Clear();hungry.PathIndex=0;hungry.Wait=0;hungry.Hunger=70;
shortage.CurrentWeather=Weather.Storm;shortage.Step();
Check(hungry.Action==Activity.Rest,"storm overrides emergency work");
NavigationChecks.Run();
