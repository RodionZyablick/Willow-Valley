namespace WillowValley.Core;

public readonly record struct Rgb(double R,double G,double B)
{
    public Rgb Mix(Rgb b,double t)=>new(R+(b.R-R)*t,G+(b.G-G)*t,B+(b.B-B)*t);
}
public readonly record struct ClimateSample(double Temperature,double Daylight,double Wind,double Precipitation,Rgb Light,double Lamp);

/// <summary>Climate is deterministic, independent of the renderer and of the simulation RNG.
/// Weather fronts last six hours; seasonal calendar and latitude are intentionally stylised.</summary>
public static class Climate
{
    private static readonly double[] CropSeason={1.0,1.18,1.08,.68};
    private static readonly double[] BaseTemp={13,25,12,-5};
    private static readonly double[] Sunrise={6,4.8,7,8};
    private static readonly double[] Sunset={19,21,17.5,16};
    private static readonly Rgb[] Dawn={new(.98,.85,.83),new(1,.77,.81),new(1,.78,.59),new(.80,.86,1)};
    private static readonly Rgb[] Day={new(.99,1,.94),new(1,.99,.91),new(1,.96,.82),new(.94,.98,1)};
    private static readonly Rgb[] Dusk={new(1,.78,.78),new(1,.61,.75),new(1,.70,.41),new(.76,.68,.96)};
    private static readonly Rgb[] Night={new(.36,.46,.66),new(.37,.42,.63),new(.37,.42,.55),new(.37,.48,.72)};
    private static uint Hash(int seed,int block,int salt)
    {
        uint x=unchecked((uint)seed*0x9E3779B9u+(uint)block*0x85EBCA6Bu+(uint)salt*0xC2B2AE35u);
        x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);
    }
    private static double Unit(int seed,int block,int salt)=>Hash(seed,block,salt)/4294967296.0;
    public static Weather WeatherAt(int seed,int tick)
    {
        int season=tick/(World.TicksPerDay*12)%4, block=tick/18;
        // Fronts are correlated across adjacent blocks, without consuming the world RNG.
        double u=Unit(seed,block/2,31)*.68+Unit(seed,block,37)*.32;
        if(season==3)return u<.40?Weather.Clear:u<.64?Weather.Clouds:u<.89?Weather.Snow:Weather.Storm;
        double rain=season==1?.76:season==2?.55:.64;
        if(u>.91)return Weather.Storm;
        if(u>rain)return Weather.Rain;
        if(u>.43)return Weather.Clouds;
        if(block%4==0&&u<.21&&season!=1)return Weather.Fog;
        return Weather.Clear;
    }
    private static double Smooth(double t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    public static ClimateSample Sample(int seed,int tick,Weather weather)
    {
        int day=tick/World.TicksPerDay, season=day/12%4;
        double hour=tick%World.TicksPerDay*24.0/World.TicksPerDay;
        double rise=Sunrise[season],set=Sunset[season];
        double light=Smooth((hour-(rise-1.4))/3.0)*(1-Smooth((hour-(set-1.4))/3.0));
        Rgb tint=hour<rise?Night[season].Mix(Dawn[season],Smooth((hour-(rise-1.5))/1.5)):
            hour<rise+2?Dawn[season].Mix(Day[season],Smooth((hour-rise)/2)):
            hour<set-2?Day[season]:hour<set?Day[season].Mix(Dusk[season],Smooth((hour-(set-2))/2)):
            Dusk[season].Mix(Night[season],Smooth((hour-set)/1.8));
        double cloud=weather switch{Weather.Clear=>0,Weather.Clouds=>.28,Weather.Fog=>.36,Weather.Rain=>.40,Weather.Snow=>.24,_=>.53};
        tint=tint.Mix(new(.65,.73,.82),cloud*light);
        double temp=BaseTemp[season]+6*Math.Cos((hour-15)*Math.PI/12)+(Unit(seed,day,51)-.5)*7-(weather is Weather.Rain or Weather.Storm?2.8:0);
        double wind=weather switch{Weather.Storm=>.95,Weather.Rain=>.55,Weather.Snow=>.40,Weather.Fog=>.06,_=>.18+Unit(seed,day,53)*.20};
        double precip=weather switch{Weather.Storm=>1,Weather.Rain=>.62,Weather.Snow=>.54,_=>0};
        return new(temp,light,wind,precip,tint,Math.Clamp(1-light+cloud*.28,0,1));
    }
    public static double LocalTemperature(ClimateSample s,Terrain terrain,bool nearWater)
    {
        double shade=terrain==Terrain.Forest?Math.Max(0,s.Temperature-19)*.28:0;
        return s.Temperature-shade+(terrain==Terrain.Stone?1.6*s.Daylight:0)-(nearWater?1.4*s.Daylight:0);
    }
    public static double CropYield(int season,double moisture,double temp)=>Math.Clamp(CropSeason[season]*(.80+.30*moisture)*(temp>30?.85:1),.46,1.4);
    public static bool BadTravel(Weather w,double snow)=>w==Weather.Storm||snow>.76;
    public static bool Snowing(int season,Weather w)=>w==Weather.Snow||(season==3&&w==Weather.Storm);
}
