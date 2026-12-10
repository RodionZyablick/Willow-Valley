using Godot;
using WillowValley.Core;

namespace WillowValley.Game;

/// <summary>Shared texture atlases, persistent sprite nodes and a common foot-anchor Y-sort layer.
/// Buildings and vegetation are rebuilt only after the world, season or building count changes.
/// No scene node is allocated for an NPC each frame.</summary>
public partial class PixelLayer : Node2D
{
    private Texture2D props=null!,people=null!,foliage=null!,weatherPeople=null!,constructionArt=null!,workArt=null!,resourceArt=null!,detailArt=null!,animalArt=null!,natureTools=null!,pastureArt=null!;
    private readonly List<Sprite2D> scenery=new();
    private readonly Dictionary<int,Sprite2D> residents=new();
    private readonly Dictionary<int,Sprite2D> fauna=new();
    private readonly Dictionary<int,bool> facingLeft=new();
    private readonly Dictionary<int,int> directions=new();
    private readonly Dictionary<int,Sprite2D> tools=new();
    private readonly Dictionary<int,Sprite2D> sites=new();
    private readonly List<(Cell Cell,Sprite2D Sprite,Texture2D Original,Rect2 Region)> resources=new();
    private int lastResourceTick=-1;
    private readonly HashSet<int> alive=new();
    private readonly List<int> removed=new();
    private World? model;
    public override void _Ready()
    {
        YSortEnabled=true;TextureFilter=TextureFilterEnum.Nearest;
        animalArt=GD.Load<Texture2D>("res://assets/art/animals.png");natureTools=GD.Load<Texture2D>("res://assets/art/nature_tools.png");pastureArt=GD.Load<Texture2D>("res://assets/art/pasture.png");
        props=GD.Load<Texture2D>("res://assets/art/props.png");
        people=GD.Load<Texture2D>("res://assets/art/people.png");
        foliage=GD.Load<Texture2D>("res://assets/art/foliage.png");
        weatherPeople=GD.Load<Texture2D>("res://assets/art/people_weather.png");
        constructionArt=GD.Load<Texture2D>("res://assets/art/construction.png");workArt=GD.Load<Texture2D>("res://assets/art/work.png");resourceArt=GD.Load<Texture2D>("res://assets/art/resources.png");detailArt=GD.Load<Texture2D>("res://assets/art/village_details.png");
    }
    private Sprite2D NewSprite(Texture2D texture,Vector2 offset)
    {
        var sprite=new Sprite2D{Texture=texture,Centered=false,Offset=offset,RegionEnabled=true,RegionFilterClipEnabled=true};
        AddChild(sprite);return sprite;
    }
    private static void Retire(Sprite2D sprite){sprite.Hide();sprite.QueueFree();}
    public void SetWorld(World world)
    {
        if(ReferenceEquals(model,world))return;
        foreach(var sprite in residents.Values)Retire(sprite);
        foreach(var sprite in fauna.Values)Retire(sprite);fauna.Clear();facingLeft.Clear();
        residents.Clear();directions.Clear();tools.Clear();foreach(var site in sites.Values)Retire(site);sites.Clear();lastResourceTick=-1;model=world;
    }
    public void RebuildScenery()
    {
        if(model==null)return;
        foreach(var sprite in scenery)Retire(sprite);scenery.Clear();resources.Clear();lastResourceTick=-1;
        var occupied=new HashSet<Cell>(model.Villages.SelectMany(v=>v.Buildings).Select(b=>b.Cell));
        foreach(var v in model.Villages)if(v.Construction!=null)occupied.Add(v.Construction.Cell);
        int season=model.Season;
        for(int y=0;y<World.Height;y++)for(int x=0;x<World.Width;x++)
        {
            var c=new Cell(x,y);if(occupied.Contains(c))continue;
            var tile=model.Tile(c);uint hash=TerrainView.Hash(x,y,model.Seed);
            int index=tile switch{Terrain.Forest=>(int)(hash%3),Terrain.Stone=>3,Terrain.Meadow when hash%19==0=>12,_=>-1};
            if(index<0)continue;
            var shift=new Vector2((int)(hash%15)-7,(int)((hash>>5)%13)-6);
            float scale=tile==Terrain.Stone ? .65f+(hash%5)*.10f : tile==Terrain.Forest ? .82f+(hash%5)*.07f : 1f;
            Texture2D atlas=tile==Terrain.Forest&&((hash>>8)%5<2)?foliage:props;
            var sprite=AddProp(index,season,TerrainView.Center(c)+shift,scale,atlas);
            if(tile is Terrain.Forest or Terrain.Stone)resources.Add((c,sprite,atlas,sprite.RegionRect));
        }
        foreach(var v in model.Villages)foreach(var b in v.Buildings)
        {
            int index=b.Kind switch{BuildingKind.Hall=>7,BuildingKind.House=>4+(v.Id+b.Cell.X+b.Cell.Y)%3,BuildingKind.Workshop=>8,BuildingKind.Farm=>9,BuildingKind.Market=>10,_=>11};
            AddProp(index,season,TerrainView.Center(b.Cell));
        }
        foreach(var v in model.Villages)
        {
            var home=model.PastureFor(v);var trough=NewSprite(pastureArt,new Vector2(-16,-34));
            trough.Position=TerrainView.Center(home)+new Vector2(12,0);trough.RegionRect=new Rect2(0,season*40,32,40);scenery.Add(trough);
        }
        foreach(var detail in VillageDetails.Create(model))
        {
            var sprite=NewSprite(detailArt,new Vector2(-16,-34));
            sprite.Position=TerrainView.Center(detail.Cell)+new Vector2(detail.OffsetX,detail.OffsetY);
            sprite.RegionRect=new Rect2((int)detail.Kind*32,season*40,32,40);scenery.Add(sprite);
        }
    }
    private Sprite2D AddProp(int index,int season,Vector2 at,float scale=1f,Texture2D? atlas=null)
    {
        var sprite=NewSprite(atlas??props,new Vector2(-32,-62));
        sprite.Position=at.Round();sprite.Scale=Vector2.One*scale;sprite.RegionRect=new Rect2(index*64,season*72,64,72);scenery.Add(sprite);return sprite;
    }
    // Update only on simulation ticks; static props are not recreated on resource changes.
    public void UpdateResources()
    {
        if(model==null||model.Tick==lastResourceTick)return;
        lastResourceTick=model.Tick;
        foreach(var r in resources)
        {
            int remaining=model.Deposits[model.Index(r.Cell)];
            int stage=remaining<=10?0:remaining<=25?1:-1;
            if(stage>=0&&model.Tile(r.Cell)==Terrain.Stone)stage+=2;
            var atlas=stage<0?r.Original:resourceArt;
            var region=stage<0?r.Region:new Rect2(stage*64,model.Season*72,64,72);
            if(r.Sprite.Texture!=atlas)r.Sprite.Texture=atlas;
            if(r.Sprite.RegionRect!=region)r.Sprite.RegionRect=region;
        }
    }
    public void UpdateSites()
    {
        if(model==null)return;
        foreach(var v in model.Villages)
        {
            if(v.Construction is not { } site)
            {if(sites.Remove(v.Id,out var old))Retire(old);continue;}
            if(!sites.TryGetValue(v.Id,out var sprite))
            {sprite=NewSprite(constructionArt,new Vector2(-32,-62));sites[v.Id]=sprite;}
            int kind=site.Kind==BuildingKind.House?0:site.Kind==BuildingKind.Farm?1:2;
            sprite.Position=TerrainView.Center(site.Cell);
            var rect=new Rect2((kind*3+site.Stage)*64,model.Season*72,64,72);
            if(sprite.RegionRect!=rect)sprite.RegionRect=rect;
        }
    }
    public void UpdateAnimals(LifeView life)
    {
        if(model==null)return;
        alive.Clear();
        foreach(var a in model.Animals)
        {
            alive.Add(a.Id);
            if(!fauna.TryGetValue(a.Id,out var sprite))
            {sprite=NewSprite(animalArt,new Vector2(-12,-16));fauna.Add(a.Id,sprite);facingLeft[a.Id]=false;}
            int dx=a.Position.X-a.Previous.X;
            if(dx!=0)facingLeft[a.Id]=dx<0;
            bool moving=a.Position!=a.Previous;
            int frame=moving?1+(int)(life.Clock*5+a.Id)%2:a.Action==AnimalActivity.Graze?3:a.Action is AnimalActivity.Sleep or AnimalActivity.Shelter?4:0;
            // 5 frames right, then 5 frames left. Young animals use the same atlas.
            sprite.RegionRect=new Rect2(((facingLeft[a.Id]?5:0)+frame)*24,(int)a.Species*20,24,20);
            Vector2 pos=TerrainView.Center(a.Previous).Lerp(TerrainView.Center(a.Position),life.Blend);
            sprite.Position=(pos+new Vector2((a.Id%5-2)*3.5f,((a.Id/5)%5-2)*3f)).Round();
            float scale=(a.Species==Species.Hen||a.Species==Species.Hare||a.Species==Species.Songbird ? .78f : .88f)*(a.AgeDays<12 ? .72f : 1f);
            sprite.Scale=Vector2.One*scale;
        }
        removed.Clear();foreach(var id in fauna.Keys)if(!alive.Contains(id))removed.Add(id);
        foreach(var id in removed){Retire(fauna[id]);fauna.Remove(id);facingLeft.Remove(id);}
    }
    public void UpdatePeople(LifeView life)
    {
        if(model==null)return;
        alive.Clear();
        int wardrobe=model.Season==3||model.Atmosphere.Temperature<2?0:model.CurrentWeather is Weather.Rain or Weather.Storm?1:-1;
        foreach(var p in model.People)
        {
            alive.Add(p.Id);
            if(!residents.TryGetValue(p.Id,out var sprite))
            {
                sprite=NewSprite(people,new Vector2(-8,-21));residents.Add(p.Id,sprite);directions[p.Id]=0;
                var tool=new Sprite2D{Texture=workArt,Centered=false,Offset=new Vector2(-12,-21),RegionEnabled=true,RegionFilterClipEnabled=true};
                sprite.AddChild(tool);tool.Hide();tools[p.Id]=tool;
            }
            bool moving=p.Previous!=p.Position;
            if(moving)
            {
                int dx=p.Position.X-p.Previous.X,dy=p.Position.Y-p.Previous.Y;
                directions[p.Id]=Math.Abs(dx)>Math.Abs(dy)?(dx<0?2:3):(dy<0?1:0);
            }
            bool working=p.PathIndex>=p.Path.Count&&!moving&&(p.Action is Activity.Farm or Activity.GatherWood or Activity.GatherStone or Activity.Build or Activity.Craft or Activity.TendAnimals or Activity.Fish);
            int frame=moving?1+((int)(life.Clock*7+p.Id)&1):working?((int)(life.Clock*3+p.Id)&1):0;
            var texture=wardrobe<0?people:weatherPeople;if(sprite.Texture!=texture)sprite.Texture=texture;
            sprite.RegionRect=new Rect2((directions[p.Id]*3+frame)*16,(int)p.Job*24+(wardrobe<0?0:wardrobe*144),16,24);
            var pos=life.PositionOf(p);
            sprite.Position=pos.Round();sprite.Scale=Vector2.One*(p.Job==Job.Child ? .55f : .75f);
            sprite.Visible=!((p.Action is Activity.Rest or Activity.Shelter)&&p.PathIndex>=p.Path.Count&&p.Id!=life.SelectedId);
            int row=working?p.Action switch{Activity.GatherWood=>0,Activity.GatherStone=>1,Activity.Farm=>2,Activity.Build=>3,Activity.Craft=>4,Activity.TendAnimals=>9,Activity.Fish=>10,_=>-1}:p.Cargo>0?5+(int)p.CargoType:-1;
            var held=tools[p.Id];held.Visible=row>=0;
            if(row>=0)held.Texture=row>=9?natureTools:workArt;
            if(row>=0)
            {
                int phase=working?(int)(life.Clock*3+p.Id)&1:moving?frame%2:0;
                held.RegionRect=new Rect2((phase+(directions[p.Id]==2?2:0))*24,(row>=9?row-9:row)*24,24,24);
            }
        }
        removed.Clear();foreach(int id in residents.Keys)if(!alive.Contains(id))removed.Add(id);
        foreach(int id in removed){Retire(residents[id]);residents.Remove(id);directions.Remove(id);tools.Remove(id);}
    }
}
