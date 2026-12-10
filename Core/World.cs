using System.Text.Json;
using System.Text.Json.Serialization;

namespace WillowValley.Core;

/// <summary>Deterministic simulation. One tick is twenty in-world minutes.</summary>
public sealed partial class World
{
    public const int Width=72, Height=48, TicksPerDay=72, PopulationLimit=300;
    public const int SaveVersion=3;
    public int Version { get; set; }=SaveVersion;
    public int Seed { get; set; }
    public uint RandomState { get; set; }=1;
    public int Tick { get; set; }
    public int NextId { get; set; }=1;
    public Terrain[] Tiles { get; set; }=Array.Empty<Terrain>();
    public int[] Deposits { get; set; }=Array.Empty<int>();
    public byte[] TrailWear { get; set; }=new byte[Footpaths.Size];
    [JsonIgnore] public int TrailRevision { get; private set; }
    [JsonIgnore] public int VisibleTrails => TrailWear.Count(n=>Footpaths.Level(n)>0);
    internal void RecordFootstep(Cell a,Cell b){if(Footpaths.Record(this,a,b))TrailRevision++;}
    public List<Village> Villages { get; set; }=new();
    public List<Person> People { get; set; }=new();
    public List<WorldEvent> Events { get; set; }=new();
    public List<DayRecord> History { get; set; }=new();
    public List<Conversation> Conversations { get; set; }=new();
    public int TotalConversations { get; set; }
    public int Births { get; set; }
    public int Deaths { get; set; }
    public int Trades { get; set; }
    public int Era { get; set; }
    public Weather CurrentWeather { get; set; }
    public double GroundWetness { get; set; }=.15;
    public double SoilMoisture { get; set; }=.60;
    public double SnowCover { get; set; }
    [JsonIgnore] public ClimateSample Atmosphere => Climate.Sample(Seed,Tick,CurrentWeather);
    public int[] Relations { get; set; }=new[]{25,30,35};
    [JsonIgnore] public int Day => Tick/TicksPerDay+1;
    [JsonIgnore] public double Hour => (Tick%TicksPerDay)*24.0/TicksPerDay;
    [JsonIgnore] public int Season => (Day-1)/12%4;
    [JsonIgnore] public int Year => (Day-1)/48+1;
    [JsonIgnore] public int BuildingCount => Villages.Sum(v=>v.Buildings.Count);
    private readonly SoundBuffer sounds=new();
    public SoundEvent[] DrainSounds()=>sounds.Drain();
    private void EmitSound(SoundKind kind,Cell cell)=>sounds.Emit(new SoundEvent(kind,cell,Tick));
    private Pathfinder? pathfinder;
    private Pathfinder Paths => pathfinder ??=new Pathfinder(this);
    private static readonly string[] Names="Ада Лина Мира Эли Лея Нора Ива Руна Ния Ася Майя Тая Лада Сола Эва Рея Луна Зоя Эна Лили Тео Лео Иво Ноа Ян Оли Рио Эрик Кай Рен Мирон Рома Арно Лев Эмиль Арт Нико Марк Сэм Илья".Split(' ');
    private static readonly string[] Traits={"любознательный","общительный","спокойный","трудолюбивый","бережливый"};
    private static readonly Job[] AdultJobs={Job.Farmer,Job.Farmer,Job.Forester,Job.Mason,Job.Artisan,Job.Merchant,Job.Forester};
    private static readonly Resource[] Resources=Enum.GetValues<Resource>();
    public World() { }
    public static World Create(int seed)
    {
        var w=new World {Seed=seed,RandomState=unchecked((uint)seed)^0x9E3779B9u,Tiles=new Terrain[Width*Height],Deposits=new int[Width*Height]};
        if(w.RandomState==0) w.RandomState=1;
        var centers=new[]{new Cell(15,15),new Cell(55,12),new Cell(53,36)};
        var names=new[]{"Ивовый берег","Лунная роща","Тихий холм"};
        double phase=w.Unit()*6.28;
        for(int y=0;y<Height;y++) for(int x=0;x<Width;x++)
        {
            var c=new Cell(x,y); double river=35+3*Math.Sin(y*.17+phase)+1.5*Math.Sin(y*.31);
            double n=Math.Sin(x*.23+phase)+Math.Cos(y*.25)+Math.Sin((x+y)*.19)+w.Unit()*.85-.42;
            int near=centers.Min(p=>p.Distance(c));
            Terrain t=Math.Abs(x-river)<2.1?(y is 12 or 13 or 33 or 34?Terrain.Bridge:Terrain.Water):Math.Abs(x-river)<3.2?Terrain.Sand:near<9?Terrain.Meadow:n>1.15?Terrain.Forest:n<-1.45?Terrain.Stone:Terrain.Meadow;
            w.Tiles[w.Index(c)]=t;
            if(t is Terrain.Forest or Terrain.Stone) w.Deposits[w.Index(c)]=40+w.Next(25);
        }
        for(int i=0;i<centers.Length;i++)
        {
            var v=new Village{Id=i,Name=names[i],Center=centers[i]}; w.Villages.Add(v);
            // Resource differences create a meaningful reason to trade.
            v.Stock[(int)Resource.Wood]+=i==0?35:0; v.Stock[(int)Resource.Stone]+=i==2?30:0;
            v.Stock[(int)Resource.Goods]+=i==1?24:0;
            foreach(var (dx,dy,kind) in VillageDetails.InitialPlots(i,seed))
            {
                var cell=new Cell(v.Center.X+dx,v.Center.Y+dy);
                w.Tiles[w.Index(cell)]=Terrain.Meadow;w.Deposits[w.Index(cell)]=0;
                v.Buildings.Add(new Building{Cell=cell,Kind=kind,BuiltDay=1});
            }
            // Every settlement gets an accessible grove and quarry, irrespective of seed.
            foreach(var t in new[]{Terrain.Forest,Terrain.Stone})
            {
                var spots=Enumerable.Range(0,Width*Height).Select(n=>new Cell(n%Width,n/Width)).Where(c=>c.Distance(v.Center)>=8&&c.Distance(v.Center)<=12&&w.Tile(c)==Terrain.Meadow&&Math.Abs(c.X-v.Center.X)<6).OrderBy(c=>c.Distance(new Cell(v.Center.X+(t==Terrain.Forest?-3:3),v.Center.Y+(i==2?-8:8)))).ThenBy(c=>c.Y).ThenBy(c=>c.X).Take(12).ToList();
                foreach(var c in spots){w.Tiles[w.Index(c)]=t;w.Deposits[w.Index(c)]=60;}
            }
            for(int p=0;p<10;p++)w.NewPerson(v,false);
        }
        w.CurrentWeather=Climate.WeatherAt(seed,0);w.InitializeNature();
        w.Log("Первые жители основали три поселения в долине.","life");w.Record();return w;
    }
    private uint Random()
    {
        uint x=RandomState; x^=x<<13;x^=x>>17;x^=x<<5;RandomState=x==0?1:x;return RandomState;
    }
    private int Next(int n)=>(int)(Random()%(uint)n);
    private double Unit()=>Random()/4294967296.0;
    private T Pick<T>(IReadOnlyList<T> list)=>list[Next(list.Count)];
    public int Index(Cell c)=>c.Y*Width+c.X;
    public bool Inside(Cell c)=>c.X>=0&&c.Y>=0&&c.X<Width&&c.Y<Height;
    public Terrain Tile(Cell c)=>Tiles[Index(c)];
    public bool Walkable(Cell c)=>Inside(c)&&Tile(c)!=Terrain.Water;
    public int Population(Village v)=>People.Count(p=>p.Village==v.Id);
    public List<Cell>? Route(Cell from,Cell to)=>Paths.Find(from,to);
    private void Log(string text,string kind)
    {
        Events.Insert(0,new WorldEvent{Day=Day,Text=text,Kind=kind});if(Events.Count>120)Events.RemoveAt(120);
    }
    private void Remember(Person p,string text)
    {
        p.Memories.Insert(0,new Memory{Day=Day,Text=text});if(p.Memories.Count>18)p.Memories.RemoveAt(18);
    }
    private Person NewPerson(Village v,bool child,Person? a=null,Person? b=null)
    {
        // Assign the least crowded house rather than scattering children randomly.
        var home=a?.Home??v.Buildings.Where(x=>x.Kind==BuildingKind.House).OrderBy(x=>People.Count(p=>p.Home==x.Cell)).First().Cell;
        var p=new Person{Id=NextId++,Village=v.Id,Name=Pick(Names),Trait=Pick(Traits),Position=home,Previous=home,Home=home,Age=child?0:19+Next(27),BornDay=Day,Job=child?Job.Child:AdultJobs[Population(v)%AdultJobs.Length]};
        if(a!=null&&b!=null)p.Parents.AddRange(new[]{a.Id,b.Id});
        p.Goal=SocialLife.ChooseGoal(p);People.Add(p);Remember(p,child?"Родился в долине":"Поселился в новом доме");return p;
    }
    private bool Assign(Person p,Cell goal,Activity action)
    {
        var path=Paths.Find(p.Position,goal);if(path==null)return false;
        p.Path=path;p.PathIndex=0;p.Action=action;p.Wait=0;return true;
    }
    private bool AtBuilding(Person p,Village v,BuildingKind k,Activity a)
    {
        var candidates=v.Buildings.Where(b=>b.Kind==k).ToList();
        return candidates.Count>0&&Assign(p,Pick(candidates).Cell,a);
    }
    private bool Gather(Person p,Terrain t,Activity a)
    {
        var choices=new List<(Cell cell,int score)>();
        // Prefer resources near the home settlement, then expand the search.
        var center=Villages[p.Village].Center;
        for(int y=Math.Max(0,center.Y-17);y<Math.Min(Height,center.Y+18);y++)for(int x=Math.Max(0,center.X-17);x<Math.Min(Width,center.X+18);x++)
        {
            var c=new Cell(x,y);
            if(Tile(c)==t&&Deposits[Index(c)]>=(t==Terrain.Forest?12:2))choices.Add((c,p.Position.Distance(c)+center.Distance(c)/2+Next(5)));
        }
        foreach(var c in choices.OrderBy(x=>x.score).Take(12))if(Assign(p,c.cell,a))return true;
        return false;
    }
    private bool PlanTrade(Person p,Village v)
    {
        if(p.Hunger>28||p.Energy<58||Day-v.LastTrade<2||Climate.BadTravel(CurrentWeather,SnowCover))return false;
        double best=10;Village? target=null;Resource give=Resource.Goods,take=Resource.Wood;
        foreach(var q in Villages.Where(q=>q.Id!=v.Id))foreach(var a in Resources)foreach(var b in Resources)
        {
            if(a==b||v.Get(a)<Reserve(v,a)+8||q.Get(b)<Reserve(q,b)+8)continue;
            double gain=v.Get(a)-q.Get(a)+q.Get(b)-v.Get(b);
            if(gain>best){best=gain;target=q;give=a;take=b;}
        }
        if(target==null||!AtBuilding(p,target,BuildingKind.Market,Activity.Trade))return false;
        p.TradeVillage=target.Id;p.Give=give;p.Take=take;v.LastTrade=Day;Remember(p,"Отправился в «"+target.Name+"»");return true;
    }
    private int Reserve(Village v,Resource r)=>r==Resource.Food?Population(v)*(Season is 2 or 3?4:3):r==Resource.Wood&&(Season is 2 or 3)?24:12;
    private bool Sheltered(Person p,Village v)=>p.PathIndex>=p.Path.Count&&
        ((p.Action is Activity.Rest or Activity.Shelter)&&p.Position==p.Home||
         p.Action==Activity.Craft&&v.Buildings.Any(b=>b.Kind==BuildingKind.Workshop&&b.Cell==p.Position)||
         (p.Action is Activity.Social or Activity.Chat)&&v.Buildings.Any(b=>b.Kind==BuildingKind.Hall&&b.Cell==p.Position));
    private double LocalTemperature(Person p,ClimateSample climate)
    {
        var c=p.Position;bool river=false;
        foreach(var d in WaterNeighbours){var n=new Cell(c.X+d.X,c.Y+d.Y);if(Inside(n)&&Tile(n)==Terrain.Water){river=true;break;}}
        return Climate.LocalTemperature(climate,Tile(c),river);
    }
    private static readonly Cell[] WaterNeighbours={new(0,1),new(0,-1),new(1,0),new(-1,0)};
    private bool Reason(Person p,bool assigned,string reason){if(assigned)p.DecisionReason=reason;return assigned;}
    private void UpdateClimate()
    {
        if(Tick%18==0)
        {
            var next=Climate.WeatherAt(Seed,Tick);
            if(next!=CurrentWeather){CurrentWeather=next;Log("Погода: "+Words.WeatherName(next).ToLowerInvariant()+".","weather");}
        }
        var a=Atmosphere;bool snow=Climate.Snowing(Season,CurrentWeather);
        GroundWetness=Math.Clamp(GroundWetness+(snow?0:a.Precipitation*.018)-(.002+.004*a.Daylight)*(a.Precipitation==0?1:.1),0,1);
        SoilMoisture=Math.Clamp(SoilMoisture+(snow?0:a.Precipitation*.009)-(.0015+Math.Max(0,a.Temperature-18)*.00022),0,1);
        double melt=Math.Min(SnowCover,Math.Max(0,a.Temperature)*.0012+.001*(Season==3?0:1));
        SnowCover=Math.Clamp(SnowCover+(snow?a.Precipitation*.022:0)-melt,0,1);
        SoilMoisture=Math.Clamp(SoilMoisture+melt*.45,0,1);
    }
    private void Plan(Person p,Village v,ClimateSample climate)
    {
        double temperature=LocalTemperature(p,climate);
        int population=Population(v);bool foodUrgent=v.Get(Resource.Food)<population*2.0;
        bool severe=CurrentWeather==Weather.Storm;
        // A hungry resident must not loop between an empty pantry and idle.
        // Deliver existing cargo first if it is safe; otherwise rest and eat edible cargo.
        bool emptyPantry=v.Get(Resource.Food)<1;
        bool canWork=p.Energy>=24&&p.Exposure<=52&&climate.Daylight>=.12&&!severe;
        if(emptyPantry&&p.Hunger>43&&canWork)
        {
            if(p.Cargo>0&&Reason(p,Assign(p,v.Center,Activity.Deliver),p.CargoType==Resource.Food?"В деревне кончилась еда — отнести урожай":"Освободить руки для добычи еды"))return;
            if(p.Cargo==0&&p.Job!=Job.Child)
            {
                if(Reason(p,AtBuilding(p,v,BuildingKind.Farm,Activity.Farm),"Нужно добыть еду: запасы иссякли"))return;
                if(PlanFish(p,v,climate))return;
            }
        }
        if(p.Hunger>43||p.Energy<24||p.Exposure>52||(climate.Daylight<.12&&p.Energy<72))
        {if(Reason(p,Assign(p,p.Home,Activity.Rest),p.Exposure>52?"Нужно согреться или остыть":p.Hunger>43?"Пора поесть":"Время отдохнуть"))return;}
        if(p.Cargo>0&&Reason(p,Assign(p,v.Center,Activity.Deliver),"Нужно доставить запасы"))return;
        bool uncomfortable=severe||temperature>30||temperature<-9||CurrentWeather==Weather.Rain&&p.Exposure>22;
        // Individual traits change the threshold, not the weather itself.
        double shelterChance=p.Trait=="бережливый"?.72:p.Trait=="трудолюбивый"?.30:.50;
        if(uncomfortable&&!foodUrgent&&Unit()<shelterChance&&Reason(p,Assign(p,p.Home,Activity.Shelter),severe?"Переждать бурю":temperature>30?"Отдых в прохладе":"Укрыться от холода и дождя"))return;
        // Funded projects need actual residents to walk to the site and work.
        if(v.Construction is { } site && p.Job!=Job.Child && !foodUrgent &&
            p.Energy>42 && p.Hunger<36 && p.Exposure<42 && ConstructionSite.SafeWeather(CurrentWeather,climate,SnowCover))
        {
            int builders=People.Count(q=>q.Village==v.Id&&q.Action==Activity.Build);
            bool skilled=p.Job is Job.Mason or Job.Artisan;
            if(builders<2&&(skilled||builders==0&&Day-site.StartedDay>=2)&&
                Reason(p,Assign(p,site.Cell,Activity.Build),"Помочь построить "+Words.BuildingName(site.Kind)))return;
        }
        bool indoor=severe||(CurrentWeather is Weather.Rain or Weather.Snow)||temperature<-5||temperature>30||climate.Daylight<.12;
        if(p.Job!=Job.Child&&v.Get(Resource.Wood)<population*2.4&&(Season is 2 or 3)&&!severe&&!foodUrgent&&Unit()<.35&&Reason(p,Gather(p,Terrain.Forest,Activity.GatherWood),"Заготовить дрова к холодам"))return;
        if(p.Goal==LifeGoal.None)p.Goal=SocialLife.ChooseGoal(p);
        bool canChat=SocialLife.Available(p,Tick);
        bool social=canChat&&(!foodUrgent||p.Job==Job.Child)&&(p.Job==Job.Child||Unit()<SocialLife.SocialChance(p)||v.FestivalDay==Day&&Unit()<.35||
            (p.Goal is LifeGoal.MakeFriends or LifeGoal.FamilyTime)&&Unit()<.18);
        // Social visits use public meeting places, never interrupting urgent cargo or shelter.
        if(social&&p.Goal==LifeGoal.FamilyTime&&p.Partner>0)
        {
            var partner=People.Find(q=>q.Id==p.Partner&&q.Village==p.Village&&SocialLife.CanListen(q,Tick)&&q.Position.Distance(p.Position)<=4);
            if(partner!=null&&!indoor&&Reason(p,Assign(p,partner.Position,Activity.Social),"Хочется провести время с семьёй"))return;
        }
        if(social)
        {
            if(indoor&&Reason(p,AtBuilding(p,v,BuildingKind.Hall,Activity.Social),"Встреча под крышей"))return;
            if(v.Buildings.Any(b=>b.Kind==BuildingKind.Garden)&&Unit()<.65&&Reason(p,AtBuilding(p,v,BuildingKind.Garden,Activity.Social),"Погода подходит для прогулки"))return;
            if(Reason(p,AtBuilding(p,v,BuildingKind.Market,Activity.Social),"Пообщаться на рынке"))return;
        }
        // A modest goal-driven choice is allowed only when urgent needs are satisfied.
        if(!foodUrgent&&!indoor&&p.Job!=Job.Child&&p.Energy>55&&p.Hunger<28&&Unit()<.12)
        {
            if(p.Goal==LifeGoal.HelpVillage&&v.Get(Resource.Food)<population*5&&Reason(p,AtBuilding(p,v,BuildingKind.Farm,Activity.Farm),"Личная цель: пополнить запасы"))return;
            if(p.Goal==LifeGoal.MasterCraft&&v.Get(Resource.Wood)>=2&&v.Get(Resource.Stone)>=1&&Reason(p,AtBuilding(p,v,BuildingKind.Workshop,Activity.Craft),"Личная цель: совершенствовать мастерство"))return;
            if(p.Goal==LifeGoal.Explore&&Reason(p,PlanTrade(p,v),"Личная цель: повидать соседние деревни"))return;
        }
        if(indoor&&!foodUrgent&&p.Job!=Job.Child&&v.Get(Resource.Wood)>=2&&v.Get(Resource.Stone)>=1&&Unit()<.55&&Reason(p,AtBuilding(p,v,BuildingKind.Workshop,Activity.Craft),"В непогоду лучше работать в помещении"))return;
        // Diversify food production when climate and local stocks allow it.
        if(p.Job!=Job.Child && (p.Job==Job.Farmer||foodUrgent) && Unit()<.24 && PlanHerd(p,v,climate))return;
        if(p.Job!=Job.Child && (p.Job==Job.Farmer||foodUrgent) && Unit()<.18 && PlanFish(p,v,climate))return;
        if(p.Job==Job.Farmer||(p.Job!=Job.Child&&v.Get(Resource.Food)<population*(Season==2?3.5:2.4)&&Unit()<.78))
        {if(Reason(p,AtBuilding(p,v,BuildingKind.Farm,Activity.Farm),Season==2?"Собрать урожай перед зимой":Season==3?"Уход за зимними запасами":"Позаботиться о продовольствии"))return;}
        if(p.Job==Job.Forester&&Reason(p,Gather(p,Terrain.Forest,Activity.GatherWood),"Пополнить запас древесины"))return;
        if(p.Job==Job.Mason&&Reason(p,Gather(p,Terrain.Stone,Activity.GatherStone),"Добыть камень для строительства"))return;
        if(p.Job==Job.Merchant&&Reason(p,PlanTrade(p,v),"Подходящие условия для торговли"))return;
        if(p.Job!=Job.Child&&v.Get(Resource.Wood)>=2&&v.Get(Resource.Stone)>=1&&Reason(p,AtBuilding(p,v,BuildingKind.Workshop,Activity.Craft),"Работа в мастерской"))return;
        if(!Reason(p,Assign(p,v.Center,Activity.Stroll),"Прогулка по поселению"))p.Action=Activity.Idle;
    }
    private void AdvanceGoal(Person p,LifeGoal goal)
    {
        if(p.Goal==LifeGoal.None)p.Goal=SocialLife.ChooseGoal(p);
        if(p.Goal!=goal)return;
        if(++p.GoalProgress<SocialLife.Target(goal))return;
        Remember(p,"Выполнил личную цель: "+SocialLife.GoalName(goal));p.GoalProgress=0;p.GoalCompleted++;
        p.Joy=Math.Min(100,p.Joy+5);p.Goal=SocialLife.ChooseGoal(p);
    }
    private void Socialize(Person p,Village v)
    {
        if(!SocialLife.Available(p,Tick))return;
        var others=People.Where(q=>q.Id!=p.Id&&q.Village==p.Village&&q.Position.Distance(p.Position)<=2&&SocialLife.CanListen(q,Tick)).ToList();
        if(others.Count==0){p.Joy=Math.Min(100,p.Joy+1);return;}
        // Familiar neighbors and partners are favored, but unfamiliar residents can meet.
        Person interlocutor;
        var partner=others.Find(q=>q.Id==p.Partner);
        var familiar=others.Where(q=>p.Friends.GetValueOrDefault(q.Id)>0).OrderByDescending(q=>p.Friends.GetValueOrDefault(q.Id)).ThenBy(q=>q.Id).ToList();
        if(p.Goal==LifeGoal.FamilyTime&&partner!=null)interlocutor=partner;
        else interlocutor=familiar.Count>0&&Unit()<.62?familiar[0]:Pick(others);
        int old=p.Friends.GetValueOrDefault(interlocutor.Id),next=Math.Min(100,old+12);
        var topic=SocialLife.ChooseTopic(p,interlocutor,v,Day,Season,CurrentWeather,LocalTemperature(p,Atmosphere),Population(v),old);
        var (line,reply)=SocialLife.Exchange(topic,Next(2));
        Conversations.Insert(0,new Conversation{Tick=Tick,SpeakerId=p.Id,ListenerId=interlocutor.Id,Speaker=p.Name,Listener=interlocutor.Name,Location=p.Position,Topic=topic,Line=line,Reply=reply});
        if(Conversations.Count>SocialLife.HistoryLimit)Conversations.RemoveAt(SocialLife.HistoryLimit);
        TotalConversations++;p.LastConversationTick=interlocutor.LastConversationTick=Tick;
        // Both agents pause together; emergencies can still interrupt this activity.
        foreach(var agent in new[]{p,interlocutor}){agent.Action=Activity.Chat;agent.Path.Clear();agent.PathIndex=0;agent.Wait=0;agent.DecisionReason="Разговор: "+SocialLife.TopicName(topic);}
        p.SocialNeed=Math.Max(0,p.SocialNeed-32);interlocutor.SocialNeed=Math.Max(0,interlocutor.SocialNeed-25);
        p.Friends[interlocutor.Id]=next;interlocutor.Friends[p.Id]=Math.Min(100,interlocutor.Friends.GetValueOrDefault(p.Id)+12);
        p.Joy=Math.Min(100,p.Joy+8);interlocutor.Joy=Math.Min(100,interlocutor.Joy+5);
        if(old==0){Remember(p,"Познакомился с "+interlocutor.Name);Remember(interlocutor,"Познакомился с "+p.Name);}
        AdvanceGoal(p,LifeGoal.MakeFriends);AdvanceGoal(interlocutor,LifeGoal.MakeFriends);
        if(p.Partner==interlocutor.Id||p.Parents.Contains(interlocutor.Id)||interlocutor.Parents.Contains(p.Id)){AdvanceGoal(p,LifeGoal.FamilyTime);AdvanceGoal(interlocutor,LifeGoal.FamilyTime);}
        if(old<36&&next>=36){Remember(p,"Подружился с "+interlocutor.Name);Remember(interlocutor,"Подружился с "+p.Name);Log($"{p.Name} и {interlocutor.Name} стали друзьями.","social");}
        bool relatives=p.Parents.Contains(interlocutor.Id)||interlocutor.Parents.Contains(p.Id)||p.Parents.Intersect(interlocutor.Parents).Any();
        if(p.Partner<0&&interlocutor.Partner<0&&p.Age>=18&&interlocutor.Age>=18&&next>=60&&!relatives)
        {p.Partner=interlocutor.Id;interlocutor.Partner=p.Id;Remember(p,"Создал семью с "+interlocutor.Name);Remember(interlocutor,"Создал семью с "+p.Name);Log($"В поселении «{v.Name}» появилась новая семья: {p.Name} и {interlocutor.Name}.","life");}
    }
    private void Finish(Person p,Village v,ClimateSample climate)
    {
        switch(p.Action)
        {
            case Activity.Deliver:
                if(p.Cargo>0){v.Add(p.CargoType,p.Cargo);p.Cargo=0;AdvanceGoal(p,LifeGoal.HelpVillage);}break;
            case Activity.Rest: case Activity.Shelter:
                if(p.Hunger>10)
                {
                    if(v.Get(Resource.Food)>=1){v.Add(Resource.Food,-1);p.Hunger=Math.Max(0,p.Hunger-64);}
                    else if(p.CargoType==Resource.Food&&p.Cargo>0){p.Cargo--;p.Hunger=Math.Max(0,p.Hunger-64);}
                }
                p.Energy=Math.Min(100,p.Energy+48);p.Joy=Math.Min(100,p.Joy+2);
                if(climate.Temperature<5&&v.Get(Resource.Wood)>=.20){v.Add(Resource.Wood,-.20);p.Exposure=Math.Max(0,p.Exposure-32);}
                else p.Exposure=Math.Max(0,p.Exposure-18);break;
            case Activity.TendAnimals:FinishHerd(p,v);break;
            case Activity.Fish:FinishFish(p,climate);break;
            case Activity.Farm:
                p.CargoType=Resource.Food;p.Cargo=Math.Max(2,(int)Math.Round((6+(int)p.Skill+(Era>0?1:0))*Climate.CropYield(Season,SoilMoisture,climate.Temperature)));p.Skill=Math.Min(6,p.Skill+.025);EmitSound(SoundKind.Farm,p.Position);AdvanceGoal(p,LifeGoal.MasterCraft);break;
            case Activity.GatherWood:case Activity.GatherStone:
                int i=Index(p.Position),n=Math.Min(Math.Max(0,Deposits[i]-(p.Action==Activity.GatherWood?8:0)),4+(int)p.Skill);Deposits[i]-=n;p.Cargo=n;p.CargoType=p.Action==Activity.GatherWood?Resource.Wood:Resource.Stone;p.Skill=Math.Min(6,p.Skill+.02);if(n>0){EmitSound(p.Action==Activity.GatherWood?SoundKind.Axe:SoundKind.Stone,p.Position);AdvanceGoal(p,LifeGoal.MasterCraft);}break;
            case Activity.Craft:
                if(v.Get(Resource.Wood)>=2&&v.Get(Resource.Stone)>=1){v.Add(Resource.Wood,-2);v.Add(Resource.Stone,-1);v.Add(Resource.Goods,3);v.Research++;p.Skill=Math.Min(6,p.Skill+.015);EmitSound(SoundKind.Craft,p.Position);AdvanceGoal(p,LifeGoal.MasterCraft);}break;
            case Activity.Build:
                if(v.Construction is { } site && p.Position==site.Cell && ConstructionSite.SafeWeather(CurrentWeather,climate,SnowCover))
                {
                    site.WorkDone++;p.Skill=Math.Min(6,p.Skill+.012);EmitSound(SoundKind.Build,p.Position);
                    if(site.WorkDone>=site.WorkRequired)CompleteConstruction(v,p,site);
                    else if(p.Hunger<36&&p.Energy>42&&p.Exposure<42){p.Wait=0;return;}
                }break;
            case Activity.Social:Socialize(p,v);if(p.Action==Activity.Chat)return;break;
            case Activity.Trade:
                if(p.TradeVillage>=0&&p.TradeVillage<Villages.Count)
                {
                    var q=Villages[p.TradeVillage];const int amount=8;
                    if(v.Get(p.Give)>=Reserve(v,p.Give)+amount&&q.Get(p.Take)>=Reserve(q,p.Take)+amount)
                    {
                        v.Add(p.Give,-amount);q.Add(p.Give,amount);q.Add(p.Take,-amount);v.Add(p.Take,amount);Trades++;AdvanceGoal(p,LifeGoal.Explore);v.Research+=2;q.Research+=2;
                        int lo=Math.Min(v.Id,q.Id),hi=Math.Max(v.Id,q.Id),ri=lo==0?hi-1:2;Relations[ri]=Math.Min(100,Relations[ri]+3);
                        Log($"{p.Name}: обмен с «{q.Name}» ({Words.ResourceName(p.Give)} / {Words.ResourceName(p.Take)}).","trade");Remember(p,"Заключил торговую сделку в «"+q.Name+"»");
                    }
                    p.TradeVillage=-1;
                    if(Assign(p,v.Center,Activity.Deliver))return;
                }break;
        }
        p.Action=Activity.Idle;p.Path.Clear();p.PathIndex=0;p.Wait=0;
    }
    public void Step()
    {
        Tick++;UpdateClimate();var climate=Atmosphere;StepNature(climate);
        for(int i=People.Count-1;i>=0;i--)
        {
            var p=People[i];var v=Villages[p.Village];p.Previous=p.Position;
            p.SocialNeed=Math.Min(100,p.SocialNeed+(p.Trait=="общительный"?.32:.20));
            bool sheltered=Sheltered(p,v);double temp=LocalTemperature(p,climate);
            double discomfort=sheltered?0:Math.Max(0,5-temp)*.040+Math.Max(0,temp-28)*.085+climate.Precipitation*.34+(CurrentWeather==Weather.Storm?.32:0);
            p.Exposure=Math.Clamp(p.Exposure+(sheltered?-2.1:discomfort-.16),0,100);
            p.Hunger=Math.Min(100,p.Hunger+.43+(sheltered?0:Math.Max(0,2-temp)*.009));p.Energy=Math.Max(0,p.Energy-.32-discomfort*.13);p.Joy=Math.Max(0,p.Joy-(p.Hunger>65 ? .12 : .018));
            if(p.Hunger>=95)p.Health-=.65;else if(p.Health>0&&p.Energy>40&&p.Hunger<40)p.Health=Math.Min(100,p.Health+.18);
            if(p.Exposure>90)p.Health-=.08;
            if(p.SocialNeed>85)p.Joy=Math.Max(0,p.Joy-.035);
            if(p.Health<=0)
            {
                People.RemoveAt(i);Deaths++;var partner=People.Find(x=>x.Id==p.Partner);if(partner!=null){partner.Partner=-1;if(partner.Goal==LifeGoal.FamilyTime){partner.Goal=LifeGoal.None;partner.GoalProgress=0;}Remember(partner,"Потерял близкого: "+p.Name);}
                Log(p.Name+" ушёл из жизни.","life");continue;
            }
            // Cancel unsafe trips, but preserve cargo and avoid restarting an existing shelter route.
            if(!sheltered&&(p.Action is not (Activity.Rest or Activity.Shelter))&&
                (p.Exposure>68||p.Action==Activity.Build&&!ConstructionSite.SafeWeather(CurrentWeather,climate,SnowCover)||p.Action==Activity.Trade&&Climate.BadTravel(CurrentWeather,SnowCover)||p.Action==Activity.Fish&&!FishingAllowed(climate)||p.Action==Activity.TendAnimals&&CurrentWeather==Weather.Storm||p.Action==Activity.Chat&&(p.Hunger>75||p.Energy<12)))
            {
                string reason=p.Action==Activity.Build?"Стройка приостановлена до подходящих условий":"Возвращается в укрытие из-за погоды";
                if(Reason(p,Assign(p,p.Home,Activity.Shelter),reason))p.TradeVillage=-1;
            }
            if(p.PathIndex<p.Path.Count)
            {
                if((SnowCover>.52||GroundWetness>.78&&CurrentWeather==Weather.Storm)&&(Tick+p.Id)%4==0)continue;
                p.Position=p.Path[p.PathIndex++];RecordFootstep(p.Previous,p.Position);if((Tick+p.Id)%3==0)EmitSound(SoundKind.Step,p.Position);continue;
            }
            if(p.Action==Activity.Idle){Plan(p,v,climate);continue;}
            int wait=p.Action switch {Activity.Rest=>7,Activity.Shelter=>6,Activity.Social=>6,Activity.Chat=>10,Activity.Farm=>6,Activity.Craft=>8,Activity.GatherWood=>4,Activity.GatherStone=>5,Activity.Build=>3,Activity.TendAnimals=>5,Activity.Fish=>7,Activity.Trade=>3,Activity.Deliver=>1,_=>3};
            // A work sound comes from an agent at its worksite, not from a random timer.
            // The finish event handles the final impact. Earlier impacts mark active work.
            if(++p.Wait>=wait)Finish(p,v,climate);
            else if(p.Wait%3==1)
            {
                if(p.Action==Activity.GatherWood&&Deposits[Index(p.Position)]>0)EmitSound(SoundKind.Axe,p.Position);
                else if(p.Action==Activity.GatherStone&&Deposits[Index(p.Position)]>0)EmitSound(SoundKind.Stone,p.Position);
                else if(p.Action==Activity.Build&&v.Construction is { } activeSite&&activeSite.Cell==p.Position)EmitSound(SoundKind.Build,p.Position);
                else if(p.Action==Activity.Craft&&v.Get(Resource.Wood)>=2&&v.Get(Resource.Stone)>=1)EmitSound(SoundKind.Craft,p.Position);
            }
        }
        if(Tick%TicksPerDay==0)Daily();
    }
    private bool Build(Village v,BuildingKind k)
    {
        if(v.Construction!=null)return false;
        var cost=ConstructionSite.Cost(k);if(cost.Wood<=0)return false;
        if(v.Get(Resource.Wood)<cost.Wood||v.Get(Resource.Stone)<cost.Stone)return false;
        var used=Villages.SelectMany(q=>q.Buildings).Select(b=>b.Cell).ToHashSet();
        foreach(var q in Villages)if(q.Construction!=null)used.Add(q.Construction.Cell);
        foreach(var a in Animals.Where(a=>a.Village>=0))used.Add(a.Home);
        var spots=new List<(Cell,int)>();
        for(int y=v.Center.Y-10;y<=v.Center.Y+10;y++)for(int x=v.Center.X-10;x<=v.Center.X+10;x++)
        {
            var c=new Cell(x,y);if(!Inside(c)||Tile(c)!=Terrain.Meadow||used.Any(b=>Math.Abs(b.X-c.X)<2&&Math.Abs(b.Y-c.Y)<2)||c.Distance(v.Center)<3||c.Distance(v.Center)>13)continue;
            spots.Add((c,c.Distance(v.Center)*3+Next(5)));
        }
        if(spots.Count==0)return false;
        var pos=spots.OrderBy(s=>s.Item2).First().Item1;
        v.Construction=new ConstructionSite{Cell=pos,Kind=k,StartedDay=Day};
        v.Add(Resource.Wood,-cost.Wood);v.Add(Resource.Stone,-cost.Stone);v.LastBuild=Day;
        Log($"«{v.Name}»: начато строительство — {Words.BuildingName(k)}.","build");return true;
    }
    private void CompleteConstruction(Village v,Person builder,ConstructionSite site)
    {
        v.Buildings.Add(new Building{Cell=site.Cell,Kind=site.Kind,BuiltDay=Day});v.Construction=null;v.LastBuild=Day;
        Remember(builder,"Помог завершить строительство: "+Words.BuildingName(site.Kind));AdvanceGoal(builder,LifeGoal.HelpVillage);
        foreach(var q in People.Where(q=>q.Village==v.Id&&q.Action==Activity.Build&&q.Id!=builder.Id))
        {q.Action=Activity.Idle;q.Path.Clear();q.PathIndex=0;q.Wait=0;}
        Log($"«{v.Name}»: завершено строительство — {Words.BuildingName(site.Kind)}.","build");
        // Move a household into new housing without teleporting anyone on the map.
        if(site.Kind==BuildingKind.House)
        {
            var groups=People.Where(q=>q.Village==v.Id).GroupBy(q=>q.Home).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key.Y).ThenBy(g=>g.Key.X).ToList();
            if(groups.Count>0&&groups[0].Count()>4)
            {
                var crowded=groups[0].ToList();var adult=crowded.FirstOrDefault(q=>q.Job!=Job.Child);
                if(adult!=null)
                {
                    var family=crowded.Where(q=>q.Id==adult.Id||q.Id==adult.Partner||q.Job==Job.Child&&(q.Parents.Contains(adult.Id)||q.Parents.Contains(adult.Partner))).ToList();
                    if(family.Count<=4)foreach(var q in family){q.Home=site.Cell;Remember(q,"Новый дом в поселении");}
                }
            }
        }
    }
    private void Daily()
    {
        if(Footpaths.Decay(TrailWear,CurrentWeather is Weather.Rain or Weather.Storm?2:1))TrailRevision++;
        for(int i=0;i<Deposits.Length;i++)
        {if(Tiles[i]==Terrain.Forest)Deposits[i]=ForestRegrowth(Season,SoilMoisture,Deposits[i],Next(4));else if(Tiles[i]==Terrain.Stone)Deposits[i]=Math.Min(65,Deposits[i]+Next(4));}
        DailyNature();
        if((Day-1)%12==0){Log("Наступает "+Words.Seasons[Season].ToLowerInvariant()+".","season");}
        foreach(var v in Villages)
        {
            var pop=People.Where(p=>p.Village==v.Id).ToList();int n=pop.Count;
            foreach(var p in pop)
            {
                if((Day-1)%48==0)
                {
                    p.Age++;
                    if(p.Age==16&&p.Job==Job.Child){p.Job=Pick(AdultJobs);p.GoalProgress=0;p.Goal=SocialLife.ChooseGoal(p);Remember(p,"Выбрал профессию: "+Words.JobName(p.Job));Log(p.Name+" вырос и нашёл своё призвание.","life");}
                    if(p.Age>78&&Unit()<(p.Age-77)*.015)p.Health=0;
                }
            }
            if(Day%7==0&&n>=6)
            {
                var need=new[]{(Resource.Food,Job.Farmer,n*3.0),(Resource.Wood,Job.Forester,40.0),(Resource.Stone,Job.Mason,35.0)}.OrderBy(x=>v.Get(x.Item1)/x.Item3).First();
                if(v.Get(need.Item1)<need.Item3)
                {
                    var options=pop.Where(p=>p.Job!=Job.Child&&p.Job!=need.Item2&&p.Action!=Activity.Trade&&pop.Count(q=>q.Job==p.Job)>1).ToList();
                    if(options.Count>0){var p=Pick(options);p.Job=need.Item2;if(p.Goal==LifeGoal.Explore){p.Goal=LifeGoal.None;p.GoalProgress=0;}Remember(p,"Освоил профессию: "+Words.JobName(p.Job));}
                }
            }
            if(v.Construction==null&&Day-v.LastBuild>=2)
            {
                if(n>=v.Capacity-3)Build(v,BuildingKind.House);
                else if(n>v.Buildings.Count(b=>b.Kind==BuildingKind.Farm)*7)Build(v,BuildingKind.Farm);
                else if(Era>0&&n>=13&&!v.Buildings.Any(b=>b.Kind==BuildingKind.Garden))Build(v,BuildingKind.Garden);
            }
            var adults=pop.Where(p=>p.Age>=18&&p.Age<=58&&p.Health>75&&p.Joy>40&&Day-p.LastChild>=14).ToList();
            if(n<v.Capacity&&People.Count<PopulationLimit&&v.Get(Resource.Food)>n*3&&adults.Count>=2&&Unit()<.38)
            {
                // Established families have priority. Unpaired adults must not split existing families.
                var pairs=adults.Select(a=>(a,b:adults.Find(b=>b.Id==a.Partner))).Where(x=>x.b!=null&&x.a.Id<x.b!.Id).ToList();
                if(pairs.Count>0)
                {
                    var (a,b)=Pick(pairs);var child=NewPerson(v,true,a,b!);a.LastChild=b!.LastChild=Day;Births++;Remember(a,"В семье появился ребёнок: "+child.Name);Remember(b!,"В семье появился ребёнок: "+child.Name);Log($"«{v.Name}»: родился малыш {child.Name}.","life");
                }
            }
            if(Day%12==0&&n>=12&&v.Get(Resource.Food)>n*4)
            {v.Add(Resource.Food,-n*.5);v.FestivalDay=Day;Log($"«{v.Name}» устраивает праздник урожая.","social");}
            // Storage losses and upkeep. Food is also consumed by agents at home.
            double[] cap={Math.Max(300,n*9),350,300,200};double[] loss={Season==1?.982:Season==3?.994:.987,.994,.997,.992};
            for(int j=0;j<4;j++)v.Stock[j]=Math.Clamp(v.Stock[j]*loss[j],0,cap[j]);
        }
        int research=Villages.Sum(v=>v.Research);int stage=research>=350&&Trades>=15?2:research>=85?1:0;
        if(stage>Era){Era=stage;Log(stage==1?"Новая эпоха: ремесло и общественные сады.":"Новая эпоха: процветающие поселения.","build");}
        Record();
    }
    private void Record()
    {
        History.Add(new DayRecord{Day=Day,Population=People.Count,Births=Births,Buildings=BuildingCount,Trades=Trades});if(History.Count>365)History.RemoveAt(0);
    }
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=false,IgnoreReadOnlyProperties=true};
    public string ToJson()=>JsonSerializer.Serialize(this,JsonOptions);
    public static World FromJson(string json)
    {
        if(json.Length>MaxSaveBytes)throw new InvalidDataException("Save text exceeds the size limit");
        var w=JsonSerializer.Deserialize<World>(json,JsonOptions)??throw new InvalidDataException("Пустое сохранение");
        // Reject malformed base data BEFORE running any legacy migration.
        w.ValidateSaveShape();
        if(!w.NatureInitialized)w.InitializeNature();
        w.Validate();return w;
    }
    public void Validate()
    {
        ValidateSaveShape();
        if(!NatureValid())throw new InvalidDataException("Invalid ecology state");
        if(!Footpaths.Valid(this))throw new InvalidDataException("Повреждённая карта троп");
        if(!Enum.IsDefined(CurrentWeather)||new[]{GroundWetness,SoilMoisture,SnowCover}.Any(x=>!double.IsFinite(x)||x<0||x>1))throw new InvalidDataException("Неверное состояние климата");
        if(Conversations==null||Conversations.Count>SocialLife.HistoryLimit||TotalConversations<Conversations.Count||Conversations.Any(c=>c.Tick<0||c.Tick>Tick||c.SpeakerId<=0||c.ListenerId<=0||c.SpeakerId==c.ListenerId||!Inside(c.Location)||!Enum.IsDefined(c.Topic)||string.IsNullOrWhiteSpace(c.Line)||string.IsNullOrWhiteSpace(c.Reply)))throw new InvalidDataException("Повреждённая история диалогов");
        var used=new HashSet<Cell>();var ids=new HashSet<int>();
        for(int i=0;i<Villages.Count;i++)
        {
            var v=Villages[i];if(v.Id!=i||!Walkable(v.Center)||v.Stock.Length!=4||v.Stock.Any(x=>!double.IsFinite(x)||x<0)||!v.Buildings.Any(b=>b.Kind==BuildingKind.House))throw new InvalidDataException("Повреждённое поселение");
            foreach(var b in v.Buildings)if(!Walkable(b.Cell)||!used.Add(b.Cell))throw new InvalidDataException("Неверная постройка");
        }
        foreach(var v in Villages)
        {
            if(v.Construction is not { } site)continue;
            if(site.WorkRequired<=0||site.WorkDone<0||site.WorkDone>=site.WorkRequired||site.StartedDay<1||site.StartedDay>Day||!Walkable(site.Cell)||Tile(site.Cell)!=Terrain.Meadow||!used.Add(site.Cell))throw new InvalidDataException("Повреждённая стройка");
        }
        foreach(var p in People)
        {
            if(p.Id<=0||p.Id>=NextId||!ids.Add(p.Id)||p.Village<0||p.Village>=Villages.Count||!Walkable(p.Position)||!Walkable(p.Home)||!Walkable(p.Previous)||p.PathIndex<0||p.PathIndex>p.Path.Count||p.Path.Any(c=>!Walkable(c))||p.Cargo<0||!double.IsFinite(p.Exposure)||p.Exposure<0||p.Exposure>100)throw new InvalidDataException("Повреждённый житель");
            if(!Enum.IsDefined(p.Job)||!Enum.IsDefined(p.CargoType)||!Enum.IsDefined(p.Give)||!Enum.IsDefined(p.Take)||p.TradeVillage< -1||p.TradeVillage>=Villages.Count||p.TradeVillage==p.Village||p.Wait<0||p.Age<0||p.BornDay<1||p.BornDay>Day||!InRange(p.Energy,0,100)||!InRange(p.Hunger,0,100)||!InRange(p.Health,0,100)||!InRange(p.Joy,0,100)||!InRange(p.Skill,1,6))throw new InvalidDataException("Invalid resident state");
            if(!double.IsFinite(p.SocialNeed)||p.SocialNeed<0||p.SocialNeed>100||p.LastConversationTick>Tick||p.LastConversationTick< -1000||!Enum.IsDefined(p.Action)||!Enum.IsDefined(p.Goal)||p.GoalProgress<0||p.GoalProgress>Math.Max(0,SocialLife.Target(p.Goal)-1)||p.GoalCompleted<0)throw new InvalidDataException("Повреждённая личность жителя");
            var last=p.Position;foreach(var c in p.Path.Skip(p.PathIndex)){if(c.Distance(last)!=1)throw new InvalidDataException("Неверный путь");last=c;}
        }
        if(NextId<1||Births<0||Deaths<0||Trades<0||Deposits.Any(n=>n<0)||Tiles.Any(t=>!Enum.IsDefined(t)))throw new InvalidDataException("Неверные показатели мира");
    }
    // A complete snapshot replaces the previous one on the same volume. If the
    // existing primary is corrupt, quarantine it rather than overwriting a good backup.
    public void Save(string path)
    {
        Validate();
        path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(stream,this,JsonOptions);
                if(stream.Length>MaxSaveBytes)throw new InvalidDataException("Save file exceeds the size limit");
                stream.Flush(true);
            }
            if(File.Exists(path))
            {
                string backup=path+".bak";
                try{Load(path);}catch(Exception ex) when(ex is InvalidDataException or JsonException or ArgumentException or NullReferenceException or IndexOutOfRangeException or OverflowException)
                {backup=path+".invalid-"+Guid.NewGuid().ToString("N");}
                File.Replace(temp,path,backup,true);
            }
            else File.Move(temp,path);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static World Load(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>MaxSaveBytes)throw new InvalidDataException("Save file exceeds the size limit");
        using var reader=new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }
    public static World LoadRecovering(string path,out bool recovered)
    {
        recovered=false;
        try{return Load(path);}
        catch(Exception primary)
        {
            if(!File.Exists(path+".bak"))throw;
            try{var world=Load(path+".bak");recovered=true;return world;}
            catch(Exception backup){throw new InvalidDataException("Primary and backup saves could not be read",new AggregateException(primary,backup));}
        }
    }
}
