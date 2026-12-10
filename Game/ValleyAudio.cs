using Godot;
using WillowValley.Core;

namespace WillowValley.Game;

/// <summary>Presentation only. A bounded positional pool and real-time throttling
/// prevent hundreds of residents, accelerated time, or loading from flooding the mix.</summary>
public partial class ValleyAudio : Node2D
{
    private const int VoiceLimit=8;
    private const string Root="res://assets/audio/";
    private readonly List<AudioStreamPlayer2D> voices=new();
    private readonly Dictionary<SoundKind,AudioStream[]> samples=new();
    private readonly Dictionary<SoundKind,double> nextAllowed=new();
    private readonly Dictionary<string,AudioStreamPlayer> beds=new();
    private readonly Dictionary<string,float> levels=new();
    private readonly Random rng=new(418);
    private readonly List<Vector2> riverCells=new(),groves=new();
    private double clock,nextBird,scanClock;
    private float riverDistance=1200,forestDistance=1200;
    private bool enabled=true;
    public float Music {get;set;}=.62f;
    public float Nature {get;set;}=.65f;
    public float Work {get;set;}=.48f;
    public bool Enabled
    {
        get=>enabled;
        set
        {
            enabled=value;
            if(!value)foreach(var p in voices)p.Stop();
            foreach(var p in beds.Values)p.StreamPaused=!value;
        }
    }
    public override void _Ready()
    {
        foreach(var kind in Enum.GetValues<SoundKind>())
        {
            string prefix=kind.ToString().ToLowerInvariant();
            samples[kind]=Enumerable.Range(0,3).Select(i=>GD.Load<AudioStream>($"{Root}{prefix}_{i}.wav")).Where(s=>s!=null).ToArray();
        }
        for(int i=0;i<VoiceLimit;i++)
        {
            var p=new AudioStreamPlayer2D{MaxDistance=650,Attenuation=1.3f,VolumeDb=-14};
            AddChild(p);voices.Add(p);
        }
        foreach(string name in new[]{"valley_theme","river","wind","rain","night"})
        {
            var stream=GD.Load<AudioStreamOggVorbis>(Root+name+".ogg");
            if(stream==null){GD.PushWarning("Missing sound: "+name);continue;}
            stream.Loop=true;
            var p=new AudioStreamPlayer{Stream=stream,VolumeDb=-80};AddChild(p);p.Play();beds[name]=p;levels[name]=0;
        }
    }
    public void SetWorld(World world)
    {
        world.DrainSounds();riverCells.Clear();groves.Clear();nextAllowed.Clear();
        foreach(var p in voices)p.Stop();
        for(int y=0;y<World.Height;y++)for(int x=0;x<World.Width;x++)
        {
            var cell=new Cell(x,y);var terrain=world.Tile(cell);
            if(terrain==Terrain.Water)riverCells.Add(TerrainView.Center(cell));
            if(terrain==Terrain.Forest)groves.Add(TerrainView.Center(cell));
        }
        scanClock=0;nextBird=clock+2;
    }
    private static float LinearDb(float gain)=>gain<=.0001f?-80:Mathf.LinearToDb(gain);
    private void MixBed(string name,float target,float dt)
    {
        if(!beds.TryGetValue(name,out var p))return;
        levels[name]=Mathf.Lerp(levels[name],Mathf.Clamp(target,0,1),1-Mathf.Exp(-1.5f*dt));
        p.VolumeDb=LinearDb(levels[name]);
    }
    private static float Nearest(List<Vector2> points,Vector2 origin)
    {
        float distance=1440000;
        foreach(var point in points)distance=Mathf.Min(distance,point.DistanceSquaredTo(origin));
        return Mathf.Sqrt(distance);
    }
    public void UpdateMix(World world,Camera2D camera,bool paused,int speed,float dt)
    {
        clock+=dt;
        var pending=world.DrainSounds(); // even while muted/paused, never replay old events
        if(!enabled)return;
        var listener=camera.GetScreenCenterPosition();
        scanClock-=dt;
        if(scanClock<=0)
        {
            scanClock=.40;riverDistance=Nearest(riverCells,listener);forestDistance=Nearest(groves,listener);
        }
        var climate=world.Atmosphere;
        float zoom=Mathf.Clamp((camera.Zoom.X-.35f)/.80f,.15f,1);
        float day=(float)climate.Daylight;
        bool rain=(world.CurrentWeather is Weather.Rain or Weather.Storm)&&world.Season!=3;
        // Music and environmental beds remain audible when simulation is paused.
        MixBed("valley_theme",Music*.70f,dt);
        MixBed("river",Nature*.65f*Mathf.Clamp(1-riverDistance/560,0,1),dt);
        MixBed("wind",Nature*(.25f+.55f*(float)climate.Wind),dt);
        MixBed("rain",rain?Nature*(.35f+.50f*(float)climate.Precipitation):0,dt);
        MixBed("night",world.Season!=3&&world.CurrentWeather!=Weather.Storm?Nature*.55f*(1-day):0,dt);
        if(paused)return;
        // One shot per kind per time window and at most three event voices per update.
        // Work events take priority over footsteps; only nearby sounds are considered.
        int played=0;
        foreach(var e in pending.OrderBy(e=>e.Kind==SoundKind.Build?0:e.Kind==SoundKind.Step?2:1)
            .ThenBy(e=>TerrainView.Center(e.Position).DistanceSquaredTo(listener)))
        {
            if(played>=3)break;
            if(TerrainView.Center(e.Position).DistanceSquaredTo(listener)>500*500)continue;
            if(TryPlay(e.Kind,TerrainView.Center(e.Position),(e.Kind is SoundKind.Sheep or SoundKind.Hen or SoundKind.Bird?Nature:Work)*zoom, speed))played++;
        }
        if(clock>=nextBird)
        {
            nextBird=clock+5+rng.NextDouble()*10;
            if(day>.55&&world.MigratingBirds>0&&!rain&&forestDistance<540&&groves.Count>0)
            {
                var point=world.Animals.Where(a=>a.Species==Species.Songbird).Select(a=>TerrainView.Center(a.Position)).OrderBy(p=>p.DistanceSquaredTo(listener)).First();
                TryPlay(SoundKind.Bird,point,Nature*.48f*zoom,1);
            }
        }
    }
    private bool TryPlay(SoundKind kind,Vector2 at,float gain,int speed)
    {
        if(gain<.01f||clock<nextAllowed.GetValueOrDefault(kind)||!samples.TryGetValue(kind,out var clips)||clips.Length==0)return false;
        var voice=voices.FirstOrDefault(p=>!p.Playing);if(voice==null)return false;
        double interval=kind switch{SoundKind.Step=>.45,SoundKind.Build=>1.6,SoundKind.Bird=>3.0,SoundKind.Sheep or SoundKind.Hen=>4.0,SoundKind.Fish=>2.4,_=>.80};
        nextAllowed[kind]=clock+interval*(speed>=5?1.5:1);
        voice.Position=at;voice.Stream=clips[rng.Next(clips.Length)];
        voice.PitchScale=.93f+(float)rng.NextDouble()*.14f;
        float level=kind switch{SoundKind.Step=>.29f,SoundKind.Farm=>.50f,SoundKind.Bird=>.75f,SoundKind.Build=>.85f,_=>.75f};
        voice.VolumeDb=LinearDb(gain*level);voice.Play();return true;
    }
}
