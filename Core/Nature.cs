using System.Text.Json.Serialization;

namespace WillowValley.Core;

public enum Species { Sheep, Hen, Deer, Hare, Songbird }
public enum AnimalActivity { Graze, Wander, Shelter, Sleep, Forage }
public sealed class Animal
{
    public int Id { get; set; }
    public Species Species { get; set; }
    // -1 means wildlife; domesticated animals stay near a village pasture.
    public int Village { get; set; }=-1;
    public Cell Home { get; set; }
    public Cell Position { get; set; }
    public Cell Previous { get; set; }
    public AnimalActivity Action { get; set; }
    public int AgeDays { get; set; }=20;
    public int LastBirthDay { get; set; }=-30;
    public double Hunger { get; set; }=10;
    public double Health { get; set; }=100;
    public int Products { get; set; }
}

/// <summary>Bounded local ecology, without navigation requests or model calls per animal.
/// Habitat types are immutable; regrowth changes biomass, not collision/pathfinding.</summary>
public sealed partial class World
{
    public const int AnimalLimit=132, FishCapacity=12, PastureCapacity=24;
    public bool NatureInitialized { get; set; }
    public uint NatureRandomState { get; set; }=1;
    public int NextAnimalId { get; set; }=1;
    public List<Animal> Animals { get; set; }=new();
    public byte[] Pasture { get; set; }=new byte[Width*Height];
    public byte[] FishStocks { get; set; }=new byte[Width*Height];
    public int AnimalBirths { get; set; }
    public int AnimalDeaths { get; set; }
    public int FishCaught { get; set; }
    public int LivestockProducts { get; set; }
    [JsonIgnore] public int MigratingBirds=>Animals.Count(a=>a.Species==Species.Songbird);
    [JsonIgnore] public int FishRemaining=>FishStocks.Sum(n=>(int)n);
    private int NatureNext(int bound)
    {
        uint x=NatureRandomState;x^=x<<13;x^=x>>17;x^=x<<5;NatureRandomState=x==0?1:x;
        return (int)(NatureRandomState%(uint)bound);
    }
    private static bool Domestic(Species s)=>s is Species.Sheep or Species.Hen;
    private bool AnimalGround(Cell c)=>Inside(c)&&Tile(c) is Terrain.Meadow or Terrain.Forest or Terrain.Sand;
    private HashSet<Cell> OccupiedNatureCells()
    {
        var occupied=Villages.SelectMany(v=>v.Buildings).Select(b=>b.Cell).ToHashSet();
        foreach(var v in Villages)if(v.Construction is { } s)occupied.Add(s.Cell);
        return occupied;
    }
    public Cell PastureFor(Village v)
    {
        // Existing homes and yards are stable; one grazing anchor per flock.
        var existing=Animals.FirstOrDefault(a=>a.Village==v.Id);
        if(existing!=null)return existing.Home;
        var occupied=OccupiedNatureCells();
        return Enumerable.Range(0,Width*Height).Select(i=>new Cell(i%Width,i/Width))
            .Where(c=>Tile(c)==Terrain.Meadow&&!occupied.Contains(c)&&c.Distance(v.Center)>=3&&c.Distance(v.Center)<=8)
            .OrderBy(c=>c.Distance(v.Center)).ThenBy(c=>c.Y).ThenBy(c=>c.X).FirstOrDefault(v.Center);
    }
    private void AddAnimal(Species species,int village,Cell home,Cell position,bool young=false)
    {
        if(Animals.Count>=AnimalLimit)return;
        Animals.Add(new Animal{Id=NextAnimalId++,Species=species,Village=village,Home=home,Position=position,Previous=position,
            AgeDays=young?0:16+NatureNext(16),LastBirthDay=Day,Products=young?0:Domestic(species)?1:0});
        if(young)AnimalBirths++;
    }
    private void InitializeNature()
    {
        if(NatureInitialized)return;
        NatureInitialized=true;NatureRandomState=unchecked((uint)Seed*0x85EBCA6Bu+0x4CF5AD43u);if(NatureRandomState==0)NatureRandomState=1;
        for(int i=0;i<Tiles.Length;i++)
        {
            Pasture[i]=Tiles[i] is Terrain.Meadow or Terrain.Forest?(byte)(16+NatureNext(9)):(byte)0;
            FishStocks[i]=Tiles[i]==Terrain.Water?(byte)(8+NatureNext(5)):(byte)0;
        }
        var occupied=OccupiedNatureCells();
        foreach(var v in Villages)
        {
            var home=PastureFor(v);
            for(int i=0;i<6;i++)AddAnimal(i<3?Species.Sheep:Species.Hen,v.Id,home,home);
        }
        var groves=Enumerable.Range(0,Tiles.Length).Select(i=>new Cell(i%Width,i/Width))
            .Where(c=>Tile(c)==Terrain.Forest&&!occupied.Contains(c)&&Villages.All(v=>v.Center.Distance(c)>=8)).ToArray();
        if(groves.Length==0)return;
        for(int i=0;i<18;i++)
        {
            var home=groves[NatureNext(groves.Length)];AddAnimal(i%3==0?Species.Deer:Species.Hare,-1,home,home);
        }
        if(Season!=3)for(int i=0;i<9;i++){var home=groves[NatureNext(groves.Length)];AddAnimal(Species.Songbird,-1,home,home);}
    }
    private bool AnimalSafe(Animal a,Cell c,HashSet<Cell> occupied)=>AnimalGround(c)&&!occupied.Contains(c)&&c.Distance(a.Home)<=(a.Village>=0?4:9);
    private static bool WeatherShelter(ClimateSample climate,Weather weather,double snow)=>weather==Weather.Storm||climate.Temperature<-7||climate.Temperature>31||snow>.72;
    private void StepNature(ClimateSample climate)
    {
        if(!NatureInitialized)InitializeNature();
        bool shelter=WeatherShelter(climate,CurrentWeather,SnowCover),night=climate.Daylight<.16;
        // Compute occupied cells only for ticks that can actually move animals.
        var occupied=OccupiedNatureCells();
        for(int i=Animals.Count-1;i>=0;i--)
        {
            var a=Animals[i];a.Previous=a.Position;
            a.Hunger=Math.Min(100,a.Hunger+(Season==3?.16:.10));
            if(a.Hunger>90)a.Health=Math.Max(0,a.Health-.12);
            else if(a.Hunger<40)a.Health=Math.Min(100,a.Health+.08);
            if(a.Health<=0){Animals.RemoveAt(i);AnimalDeaths++;continue;}
            if(!night&&!shelter&&a.Village>=0&&(Tick+a.Id*7)%101==0)
                EmitSound(a.Species==Species.Hen?SoundKind.Hen:SoundKind.Sheep,a.Position);
            if((Tick+a.Id)% (a.Species==Species.Hen?3:4)!=0)continue;
            bool needsShelter=shelter||(a.Village>=0&&night)||a.Species==Species.Songbird&&night;
            if(needsShelter)
            {
                a.Action=night?AnimalActivity.Sleep:AnimalActivity.Shelter;
                // Stay near the pasture/den; forest tiles provide cover for wild animals.
                // Forest cover still provides a little winter forage, even under snow.
                if(a.Village<0&&Tile(a.Position)==Terrain.Forest&&a.Hunger>24&&NatureNext(3)==0)
                    a.Hunger=Math.Max(0,a.Hunger-2.4);
                if(a.Position!=a.Home)
                {
                    var choices=WaterNeighbours.Select(d=>new Cell(a.Position.X+d.X,a.Position.Y+d.Y))
                        .Where(c=>AnimalSafe(a,c,occupied)&&c.Distance(a.Home)<a.Position.Distance(a.Home)).ToArray();
                    if(choices.Length>0)a.Position=choices[NatureNext(choices.Length)];
                }
                continue;
            }
            int at=Index(a.Position);bool canGraze=Pasture[at]>0&&SnowCover<.55;
            if(a.Hunger>12&&canGraze)
            {
                Pasture[at]--;a.Hunger=Math.Max(0,a.Hunger-(Season==3?1.8:4.5));a.Action=AnimalActivity.Graze;continue;
            }
            // Wild animals can find winter forage in forest habitat; livestock depends on care.
            if(a.Village<0&&Tile(a.Position)==Terrain.Forest&&a.Hunger>18&&NatureNext(3)==0)
            {a.Hunger=Math.Max(0,a.Hunger-3.2);a.Action=AnimalActivity.Forage;continue;}
            var options=WaterNeighbours.Select(d=>new Cell(a.Position.X+d.X,a.Position.Y+d.Y)).Where(c=>AnimalSafe(a,c,occupied)).ToArray();
            if(options.Length>0&&NatureNext(4)!=0)
            {
                int best=int.MinValue;Cell target=a.Position;
                foreach(var c in options)
                {
                    int score=NatureNext(12)+(a.Hunger>18?Pasture[Index(c)]/2:0)+(a.Village<0&&Tile(c)==Terrain.Forest?3:0);
                    if(score>best){best=score;target=c;}
                }
                a.Position=target;a.Action=AnimalActivity.Wander;
            }
            else a.Action=AnimalActivity.Forage;
        }
    }
    public static int ForestRegrowth(int season,double moisture,int biomass,int roll)
    {
        // Saplings recover slowly, especially during winter or drought.
        int growth=season==3?roll==0?1:0:moisture<.22?roll==0?1:0:season==0?1+roll:roll;
        if(biomass<=10)growth=Math.Min(growth,1);
        return Math.Min(65,biomass+growth);
    }
    private void DailyNature()
    {
        for(int i=0;i<Tiles.Length;i++)
        {
            if(Tiles[i] is Terrain.Meadow or Terrain.Forest)
                Pasture[i]=(byte)Math.Min(PastureCapacity,Pasture[i]+(Season==3||SnowCover>.55?0:SoilMoisture<.25?1:3));
            if(Tiles[i]==Terrain.Water)
                FishStocks[i]=(byte)Math.Min(FishCapacity,FishStocks[i]+(Season==0?2:Season==3?0:1));
        }
        // Migration is a population event, not a death or birth.
        if(Season==3&&Animals.RemoveAll(a=>a.Species==Species.Songbird)>0)Log("Певчие птицы улетели на зимовку.","nature");
        if(Season==0&&(Day-1)%48==0&&!Animals.Any(a=>a.Species==Species.Songbird))
        {
            var homes=Animals.Where(a=>a.Village<0&&Tile(a.Home)==Terrain.Forest).Select(a=>a.Home).Distinct().ToArray();
            if(homes.Length==0)homes=Enumerable.Range(0,Tiles.Length).Where(i=>Tiles[i]==Terrain.Forest).Select(i=>new Cell(i%Width,i/Width)).Take(9).ToArray();
            if(homes.Length>0){for(int i=0;i<9&&Animals.Count<AnimalLimit;i++){var home=homes[NatureNext(homes.Length)];AddAnimal(Species.Songbird,-1,home,home);}Log("В долину вернулись певчие птицы.","nature");}
        }
        var snapshot=Animals.ToArray();var occupied=OccupiedNatureCells();int before=AnimalBirths;
        foreach(var a in snapshot)
        {
            a.AgeDays++;
            if(a.Village>=0&&a.AgeDays>=12&&a.Hunger<40&&a.Health>60&&a.Products<3&&Season!=3)a.Products++;
            if(Season==3||a.Species==Species.Songbird||a.Hunger>30||a.Health<75||a.AgeDays<12||Day-a.LastBirthDay<10||Animals.Count>=AnimalLimit)continue;
            int cap=a.Village>=0?8:a.Species==Species.Deer?15:24;
            if(Animals.Count(b=>b.Species==a.Species&&b.Village==a.Village)>=cap||NatureNext(9)!=0)continue;
            var mate=snapshot.FirstOrDefault(b=>b.Id!=a.Id&&b.Species==a.Species&&b.Village==a.Village&&b.AgeDays>=12&&b.Health>75&&b.Hunger<30&&Day-b.LastBirthDay>=10&&b.Position.Distance(a.Position)<=4);
            if(mate==null||!AnimalSafe(a,a.Position,occupied))continue;
            a.LastBirthDay=mate.LastBirthDay=Day;AddAnimal(a.Species,a.Village,a.Home,a.Position,true);
        }
        if(AnimalBirths>before)Log($"В долине появилось детёнышей: {AnimalBirths-before}.","nature");
    }
    private bool PlanHerd(Person p,Village v,ClimateSample climate)
    {
        if(p.Job==Job.Child||climate.Daylight<.18||CurrentWeather==Weather.Storm)return false;
        var herd=Animals.Where(a=>a.Village==v.Id).ToArray();if(herd.Length==0)return false;
        bool hungry=herd.Any(a=>a.Hunger>35);bool product=herd.Any(a=>a.Products>0);
        if(!hungry&&!product||People.Any(q=>q.Village==v.Id&&q.Action==Activity.TendAnimals))return false;
        if(hungry&&!product&&v.Get(Resource.Food)<=Population(v)*1.6+.25)return false;
        if(!Assign(p,herd[0].Home,Activity.TendAnimals))return false;
        p.DecisionReason=hungry?"Позаботиться о животных":"Собрать яйца и шерсть";return true;
    }
    private bool FishingAllowed(ClimateSample climate)=>climate.Daylight>.22&&CurrentWeather!=Weather.Storm&&SnowCover<.52&&climate.Temperature>-4;
    private Cell? FishAt(Cell shore)
    {
        if(!Walkable(shore)||Tile(shore)==Terrain.Bridge)return null;
        return WaterNeighbours.Select(d=>new Cell(shore.X+d.X,shore.Y+d.Y)).Where(c=>Inside(c)&&Tile(c)==Terrain.Water&&FishStocks[Index(c)]>0)
            .OrderByDescending(c=>FishStocks[Index(c)]).Select(c=>(Cell?)c).FirstOrDefault();
    }
    private bool PlanFish(Person p,Village v,ClimateSample climate)
    {
        if(p.Job==Job.Child||!FishingAllowed(climate)||People.Any(q=>q.Village==v.Id&&q.Action==Activity.Fish))return false;
        var banks=Enumerable.Range(0,Tiles.Length).Select(i=>new Cell(i%Width,i/Width))
            .Where(c=>c.Distance(v.Center)<=25&&FishAt(c) is { } water&&FishStocks[Index(water)]>=3)
            .OrderBy(c=>p.Position.Distance(c)+c.Distance(v.Center)/2).Take(10);
        foreach(var c in banks)if(Assign(p,c,Activity.Fish)){p.DecisionReason="Порыбачить на берегу";return true;}
        return false;
    }
    private void FinishHerd(Person p,Village v)
    {
        var herd=Animals.Where(a=>a.Village==v.Id&&a.Home==p.Position&&a.Position.Distance(p.Position)<=4).OrderByDescending(a=>a.Hunger).ToArray();
        if(herd.Length==0)return;
        foreach(var a in herd)
        {
            if(a.Hunger>22&&v.Get(Resource.Food)>Population(v)*1.6+.25){v.Add(Resource.Food,-.25);a.Hunger=Math.Max(0,a.Hunger-24);}
        }
        var species=herd.Any(a=>a.Species==Species.Hen&&a.Products>0)?Species.Hen:Species.Sheep;
        int units=0;
        foreach(var a in herd.Where(a=>a.Species==species&&a.Products>0))
        {int n=Math.Min(a.Products,6-units);a.Products-=n;units+=n;if(units>=6)break;}
        if(units>0){p.CargoType=species==Species.Hen?Resource.Food:Resource.Goods;p.Cargo=units;LivestockProducts+=units;AdvanceGoal(p,LifeGoal.HelpVillage);}
        EmitSound(herd[0].Species==Species.Hen?SoundKind.Hen:SoundKind.Sheep,p.Position);
    }
    private void FinishFish(Person p,ClimateSample climate)
    {
        if(!FishingAllowed(climate)||FishAt(p.Position) is not { } water)return;
        int at=Index(water),units=Math.Min(FishStocks[at],3+(int)p.Skill/3);FishStocks[at]-=(byte)units;
        p.CargoType=Resource.Food;p.Cargo=units;FishCaught+=units;EmitSound(SoundKind.Fish,p.Position);AdvanceGoal(p,LifeGoal.MasterCraft);
    }
    private bool NatureValid()
    {
        if(!NatureInitialized||NatureRandomState==0||Animals==null||Animals.Count>AnimalLimit||Pasture==null||FishStocks==null||Pasture.Length!=Tiles.Length||FishStocks.Length!=Tiles.Length||NextAnimalId<1||AnimalBirths<0||AnimalDeaths<0||FishCaught<0||LivestockProducts<0)return false;
        for(int i=0;i<Tiles.Length;i++)if(Pasture[i]>PastureCapacity||FishStocks[i]>FishCapacity||Tiles[i]!=Terrain.Water&&FishStocks[i]!=0||Tiles[i] is not (Terrain.Meadow or Terrain.Forest)&&Pasture[i]!=0)return false;
        var ids=new HashSet<int>();
        foreach(var a in Animals)if(a.Id<=0||a.Id>=NextAnimalId||!ids.Add(a.Id)||!Enum.IsDefined(a.Species)||!Enum.IsDefined(a.Action)||a.Village< -1||a.Village>=Villages.Count||Domestic(a.Species)!=(a.Village>=0)||!Walkable(a.Home)||!Walkable(a.Position)||!Walkable(a.Previous)||a.Position.Distance(a.Previous)>1||a.Position.Distance(a.Home)>(a.Village>=0?4:9)||!double.IsFinite(a.Hunger)||a.Hunger<0||a.Hunger>100||!double.IsFinite(a.Health)||a.Health<=0||a.Health>100||a.AgeDays<0||a.LastBirthDay>Day||a.Products<0||a.Products>3)return false;
        return true;
    }
}
