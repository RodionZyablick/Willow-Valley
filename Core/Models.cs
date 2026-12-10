namespace WillowValley.Core;

public enum Terrain { Meadow, Forest, Stone, Water, Bridge, Sand }
public enum BuildingKind { Hall, House, Farm, Market, Workshop, Garden }
public enum Job { Farmer, Forester, Mason, Artisan, Merchant, Child }
public enum Activity { Idle, Farm, GatherWood, GatherStone, Craft, Deliver, Rest, Social, Trade, Stroll, Shelter, Chat, Build, TendAnimals, Fish }
public enum Resource { Food, Wood, Stone, Goods }
public enum Weather { Clear, Clouds, Rain, Snow, Fog, Storm }
public readonly record struct Cell(int X, int Y)
{
    public int Distance(Cell other) => Math.Abs(X-other.X)+Math.Abs(Y-other.Y);
}
public sealed class Building
{
    public Cell Cell { get; set; }
    public BuildingKind Kind { get; set; }
    public int BuiltDay { get; set; }
}
public sealed class Village
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public Cell Center { get; set; }
    public List<Building> Buildings { get; set; } = new();
    public double[] Stock { get; set; } = new double[] { 120, 65, 42, 12 };
    public ConstructionSite? Construction { get; set; }
    public int LastBuild { get; set; }
    public int LastTrade { get; set; } = -3;
    public int Research { get; set; }
    public int FestivalDay { get; set; }
    public int Capacity => Buildings.Count(b=>b.Kind==BuildingKind.House)*4;
    public double Get(Resource r) => Stock[(int)r];
    public void Add(Resource r, double amount) => Stock[(int)r]=Math.Max(0,Stock[(int)r]+amount);
}
public sealed class Memory
{
    public int Day { get; set; }
    public string Text { get; set; } = "";
}
public sealed class Person
{
    public int Id { get; set; }
    public int Village { get; set; }
    public string Name { get; set; } = "";
    public string Trait { get; set; } = "";
    public Cell Position { get; set; }
    public Cell Previous { get; set; }
    public Cell Home { get; set; }
    public int Age { get; set; }
    public int BornDay { get; set; }
    public Job Job { get; set; }
    public Activity Action { get; set; }
    public double Energy { get; set; } = 95;
    public double Hunger { get; set; } = 8;
    public double Health { get; set; } = 100;
    public double Joy { get; set; } = 75;
    public double SocialNeed { get; set; } = 15;
    public int LastConversationTick { get; set; } = -1000;
    public LifeGoal Goal { get; set; }
    public int GoalProgress { get; set; }
    public int GoalCompleted { get; set; }
    public double Exposure { get; set; }
    public string DecisionReason { get; set; } = "";
    public double Skill { get; set; } = 1;
    public List<Cell> Path { get; set; } = new();
    public int PathIndex { get; set; }
    public int Wait { get; set; }
    public Resource CargoType { get; set; }
    public int Cargo { get; set; }
    public int TradeVillage { get; set; } = -1;
    public Resource Give { get; set; }
    public Resource Take { get; set; }
    public int Partner { get; set; } = -1;
    public int LastChild { get; set; } = -20;
    public List<int> Parents { get; set; } = new();
    public Dictionary<int,int> Friends { get; set; } = new();
    public List<Memory> Memories { get; set; } = new();
}
public sealed class WorldEvent
{
    public int Day { get; set; }
    public string Text { get; set; } = "";
    public string Kind { get; set; } = "life";
}
public sealed class DayRecord
{
    public int Day { get; set; }
    public int Population { get; set; }
    public int Births { get; set; }
    public int Buildings { get; set; }
    public int Trades { get; set; }
}
public static class Words
{
    public static string JobName(Job job) => job switch { Job.Farmer=>"Фермер",Job.Forester=>"Лесник",Job.Mason=>"Каменщик",Job.Artisan=>"Ремесленник",Job.Merchant=>"Торговец",_=>"Ребёнок" };
    public static string ActivityName(Activity a) => a switch { Activity.Farm=>"Ухаживает за полем",Activity.GatherWood=>"Собирает древесину",Activity.GatherStone=>"Добывает камень",Activity.Craft=>"Работает в мастерской",Activity.Deliver=>"Возвращается домой",Activity.Rest=>"Отдыхает",Activity.Social=>"Ищет собеседника",Activity.Chat=>"Разговаривает",Activity.Build=>"Строит",Activity.TendAnimals=>"Ухаживает за животными",Activity.Fish=>"Рыбачит",Activity.Trade=>"Путешествует с товарами",Activity.Stroll=>"Гуляет",Activity.Shelter=>"Пережидает непогоду",_=>"Выбирает занятие" };
    public static string BuildingName(BuildingKind k) => k switch {BuildingKind.House=>"дом",BuildingKind.Farm=>"поле",BuildingKind.Garden=>"сад",BuildingKind.Workshop=>"мастерская",BuildingKind.Market=>"рынок",_=>"ратуша"};
    public static string ResourceName(Resource r) => r switch {Resource.Food=>"еда",Resource.Wood=>"дерево",Resource.Stone=>"камень",_=>"товары"};
    public static readonly string[] Seasons = {"Весна","Лето","Осень","Зима"};
    public static string WeatherName(Weather w) => w switch {Weather.Rain=>"Дождь",Weather.Snow=>"Снег",Weather.Clouds=>"Облачно",Weather.Fog=>"Туман",Weather.Storm=>"Буря",_=>"Ясно"};
}
