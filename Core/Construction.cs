namespace WillowValley.Core;

// One funded project per village. Capacity and production only change on completion.
public sealed class ConstructionSite
{
    public Cell Cell { get; set; }
    public BuildingKind Kind { get; set; }
    public int StartedDay { get; set; }
    public int WorkDone { get; set; }
    public int WorkRequired => Kind switch { BuildingKind.House=>24, BuildingKind.Farm=>12, BuildingKind.Garden=>15, _=>0 };
    public int Stage => WorkRequired>0?Math.Clamp(WorkDone*3/WorkRequired,0,2):0;
    public static (int Wood,int Stone) Cost(BuildingKind kind)=>kind switch
    {
        BuildingKind.House=>(18,8),BuildingKind.Farm=>(10,3),BuildingKind.Garden=>(12,10),_=>(0,0)
    };
    public static bool SafeWeather(Weather weather,ClimateSample climate,double snow)=>
        weather!=Weather.Storm&&climate.Daylight>=.18&&climate.Temperature>=-12&&climate.Temperature<=34&&snow<.80;
}
