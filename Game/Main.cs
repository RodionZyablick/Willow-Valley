using Godot;
using WillowValley.Core;
using SimResource=WillowValley.Core.Resource;

namespace WillowValley.Game;

public partial class Main : Node2D
{
    private const double TickSeconds=.20;
    private World world=null!;
    private TerrainView terrain=null!;
    private SettlementView settlements=null!;
    private LifeView life=null!;
    private PixelLayer pixels=null!;
    private AtmosphereView atmosphere=null!;
    private GlowView glow=null!;
    private GroundAtmosphere groundWeather=null!;
    private Camera2D camera=null!;
    private CanvasModulate lighting=null!;
    private ValleyAudio audio=null!;
    private PanelContainer mixer=null!;
    private DialogueOverlay dialogue=null!;
    private bool showTalk=true;
    private Control hud=null!;
    private Label calendar=null!, overview=null!, journal=null!, inspector=null!, status=null!;
    private Button pauseButton=null!,tourButton=null!,soundButton=null!,followButton=null!;
    private readonly Dictionary<int,Button> speedButtons=new();
    private string savePath="";
    private Vector2 focus;
    private float desiredZoom=.6f, visualTime;
    private double accumulator, uiClock, saveClock, tourClock;
    private int speed=1, tourIndex, selected=-1, lastSeason=-1,lastBuildings=-1,lastTrailRevision=-1;
    private string lastSites="";
    private bool paused, zen, tour, follow, dragging, sound=true;
    private bool smokeTest, inMenu, sessionStarted;
    private int smokeFrames;
    private Control menuRoot=null!;
    private string notice="";
    private double noticeTime;
    private static Color C(string hex)=>new(hex);

    public override void _Ready()
    {
        GetWindow().MinSize=new Vector2I(1050,680);
        smokeTest=OS.GetCmdlineUserArgs().Contains("--wv-smoke-test");
        savePath=smokeTest?"":ProjectSettings.GlobalizePath("user://world_v060.json");
        world=World.Create(24017);
        terrain=new TerrainView();AddChild(terrain);
        settlements=new SettlementView();AddChild(settlements);
        groundWeather=new GroundAtmosphere();AddChild(groundWeather);
        pixels=new PixelLayer();AddChild(pixels);
        life=new LifeView();AddChild(life);
        lighting=new CanvasModulate();AddChild(lighting);
        camera=new Camera2D();AddChild(camera);camera.MakeCurrent();
        glow=new GlowView{Camera=camera};AddChild(glow);
        atmosphere=new AtmosphereView{Camera=camera};AddChild(atmosphere);
        audio=new ValleyAudio();AddChild(audio);
        CreateHud();
        string legacyPath=ProjectSettings.GlobalizePath("user://world_v03.json");
        string recentPath=ProjectSettings.GlobalizePath("user://world_v04.json");
        string constructionPath=ProjectSettings.GlobalizePath("user://world_v05.json");
        string trailPath=ProjectSettings.GlobalizePath("user://world_v051.json");
        string readPath=HasSave(savePath)?savePath:HasSave(trailPath)?trailPath:HasSave(constructionPath)?constructionPath:HasSave(recentPath)?recentPath:legacyPath;
        if(!smokeTest&&HasSave(readPath))
        {
            try{world=World.LoadRecovering(readPath,out bool recovered);notice=recovered?"Мир восстановлен из резервной копии":readPath==savePath?"Мир восстановлен":"Старый мир перенесён; исходный файл сохранён";noticeTime=5;}
            catch(Exception ex){notice="Сохранение не прочитано: "+ex.Message;noticeTime=8;GD.PushWarning(notice);try{System.IO.File.Copy(readPath,savePath+".invalid-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),false);}catch(Exception e){GD.PushWarning(e.Message);}}
        }
        SetWorld(world);RefreshHud();
        CreateMenu();
        if(smokeTest)menuRoot.Visible=false;else OpenMenu();
    }
    private static bool HasSave(string path)=>path.Length>0&&(System.IO.File.Exists(path)||System.IO.File.Exists(path+".bak"));
    private void CreateMenu()
    {
        var layer=new CanvasLayer{Layer=3};AddChild(layer);
        menuRoot=new Control{MouseFilter=Control.MouseFilterEnum.Stop};layer.AddChild(menuRoot);menuRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var dim=new ColorRect{Color=new Color(.025f,.06f,.055f,.57f),MouseFilter=Control.MouseFilterEnum.Ignore};menuRoot.AddChild(dim);dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center=new CenterContainer();menuRoot.AddChild(center);center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel=new PanelContainer{CustomMinimumSize=new Vector2(390,0)};
        panel.AddThemeStyleboxOverride("panel",Style(new Color(.09f,.15f,.14f,.98f),C("#7d927a"),16));center.AddChild(panel);
        var col=Column(panel,14);
        var title=Text(col,"W I L L O W   V A L L E Y",26);title.HorizontalAlignment=HorizontalAlignment.Center;
        var subtitle=Text(col,"Маленький мир, который живёт сам",16,true);subtitle.HorizontalAlignment=HorizontalAlignment.Center;
        Btn(col,"Войти в долину",()=>BeginSession(false));
        Btn(col,"Тихий режим · наблюдать",()=>BeginSession(true));
        Btn(col,"Новая долина",()=>{BeginSession(false);NewWorld();});
        if(notice.Length>0)Text(col,notice,13,true);
        Btn(col,"Выход",()=>GetTree().Quit());
        var version=Text(col,"0.6.3 · SETUP 2  ·  C# / GODOT",12,true);version.HorizontalAlignment=HorizontalAlignment.Center;
    }
    private void OpenMenu()
    {
        if(smokeTest||menuRoot==null)return;
        paused=true;dragging=false;inMenu=true;hud.Visible=false;menuRoot.Visible=true;mixer.Visible=false;
    }
    private void BeginSession(bool quiet)
    {
        sessionStarted=true;inMenu=false;menuRoot.Visible=false;paused=false;zen=quiet;hud.Visible=!quiet;
        tour=quiet;follow=false;tourClock=0;RefreshHud();
    }
    private void SmokeCheck()
    {
        if(!smokeTest||++smokeFrames<120)return;
        try
        {
            if(world.Tick<120)throw new InvalidOperationException("Simulation did not advance");
            world.Validate();
            var snapshot=world.ToJson();if(World.FromJson(snapshot).ToJson()!=snapshot)throw new InvalidOperationException("Save round trip failed");
            foreach(string art in new[]{"animals","construction","foliage","glow","ground","nature_tools","pasture","people","people_weather","props","resources","village_details","work"})
                if(GD.Load<Texture2D>($"res://assets/art/{art}.png")==null)throw new InvalidOperationException("Missing texture: "+art);
            foreach(string name in new[]{"valley_theme","river","wind","rain","night"})
                if(GD.Load<AudioStream>($"res://assets/audio/{name}.ogg")==null)throw new InvalidOperationException("Missing audio: "+name);
            foreach(var kind in Enum.GetValues<SoundKind>())for(int i=0;i<3;i++)
                if(GD.Load<AudioStream>($"res://assets/audio/{kind.ToString().ToLowerInvariant()}_{i}.wav")==null)throw new InvalidOperationException("Missing work sound: "+kind);
            GD.Print($"WV_SMOKE_OK tick={world.Tick} people={world.People.Count} animals={world.Animals.Count}");GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError("WV_SMOKE_FAILED: "+ex);GetTree().Quit(1);}
    }
    private void SetWorld(World value)
    {
        world=value;dialogue.WorldModel=value;audio.SetWorld(value);terrain.WorldModel=value;settlements.WorldModel=value;life.WorldModel=value;pixels.SetWorld(value);glow.WorldModel=value;atmosphere.WorldModel=value;groundWeather.WorldModel=value;
        var initial=value.Atmosphere.Light;lighting.Color=new Color((float)initial.R,(float)initial.G,(float)initial.B);groundWeather.Wetness=(float)value.GroundWetness;groundWeather.Snow=(float)value.SnowCover;
        lastSeason=-1;lastBuildings=-1;lastTrailRevision=-1;lastSites="";selected=-1;follow=false;accumulator=0;tourClock=0;tourIndex=0;
        focus=TerrainView.Center(world.Villages[0].Center);desiredZoom=1.15f;camera.Position=focus;camera.Zoom=Vector2.One*desiredZoom;
        RedrawStatic();RefreshHud();
    }
    private void RedrawStatic()
    {
        string sites=string.Join(";",world.Villages.Select(v=>v.Construction is { } site?$"{v.Id}:{site.Cell.X},{site.Cell.Y}":"-"));
        bool seasonChanged=lastSeason!=world.Season;
        if(seasonChanged)terrain.QueueRedraw();
        if(seasonChanged||lastTrailRevision!=world.TrailRevision){settlements.QueueRedraw();lastTrailRevision=world.TrailRevision;}
        if(seasonChanged||lastBuildings!=world.BuildingCount||sites!=lastSites)
        {
            lastSeason=world.Season;lastBuildings=world.BuildingCount;lastSites=sites;
            pixels.RebuildScenery();glow.SetDetails(VillageDetails.Create(world));
        }
        pixels.UpdateSites();pixels.UpdateResources();
    }
    public override void _Process(double delta)
    {
        if(world==null||camera==null)return;
        delta=Math.Min(delta,.2);visualTime+=(float)delta;
        if(smokeTest)world.Step();
        else if(!paused)
        {
            accumulator+=delta*speed;
            int steps=0;
            while(accumulator>=TickSeconds&&steps<24){world.Step();accumulator-=TickSeconds;steps++;}
            if(steps==24)accumulator=Math.Min(accumulator,TickSeconds);
        }
        life.Blend=paused?1:(float)Math.Clamp(accumulator/TickSeconds,0,1);life.Clock=visualTime;life.SelectedId=selected;life.QueueRedraw();pixels.UpdatePeople(life);pixels.UpdateAnimals(life);
        RedrawStatic();
        var climate=world.Atmosphere;
        var target=new Color((float)climate.Light.R,(float)climate.Light.G,(float)climate.Light.B);
        float ease=1-Mathf.Exp(-2*(float)delta);
        lighting.Color=lighting.Color.Lerp(target,ease);
        glow.Strength=Mathf.Lerp(glow.Strength,(float)climate.Lamp,ease);glow.Clock=visualTime;glow.QueueRedraw();
        groundWeather.Wetness=Mathf.Lerp(groundWeather.Wetness,(float)world.GroundWetness,ease);
        groundWeather.Snow=Mathf.Lerp(groundWeather.Snow,(float)world.SnowCover,ease);groundWeather.Clock=visualTime;groundWeather.QueueRedraw();
        atmosphere.Clock=visualTime;atmosphere.UpdateWeather((float)delta);
        if(tour)
        {
            tourClock+=delta;if(tourClock>17){tourClock=0;tourIndex=(tourIndex+1)%world.Villages.Count;}
            focus=TerrainView.Center(world.Villages[tourIndex].Center)+new Vector2(Mathf.Sin(visualTime*.13f)*42,Mathf.Cos(visualTime*.1f)*30);
            desiredZoom=1.12f+Mathf.Sin(visualTime*.12f)*.07f;
        }
        if(follow)
        {
            var p=world.People.Find(p=>p.Id==selected);
            if(p==null){follow=false;selected=-1;}else focus=life.PositionOf(p);
        }
        Vector2 motion=Vector2.Zero;
        if(Input.IsPhysicalKeyPressed(Key.W)||Input.IsPhysicalKeyPressed(Key.Up))motion.Y--;
        if(Input.IsPhysicalKeyPressed(Key.S)||Input.IsPhysicalKeyPressed(Key.Down))motion.Y++;
        if(Input.IsPhysicalKeyPressed(Key.A)||Input.IsPhysicalKeyPressed(Key.Left))motion.X--;
        if(Input.IsPhysicalKeyPressed(Key.D)||Input.IsPhysicalKeyPressed(Key.Right))motion.X++;
        if(!inMenu&&motion!=Vector2.Zero){StopTracking();focus+=motion.Normalized()*(500*(float)delta/desiredZoom);}
        focus=new Vector2(Mathf.Clamp(focus.X,0,TerrainView.MapSize.X),Mathf.Clamp(focus.Y,0,TerrainView.MapSize.Y));
        float smoothing=1-Mathf.Exp(-(dragging?18:4)*(float)delta);
        camera.Position=camera.Position.Lerp(focus,smoothing);camera.Zoom=camera.Zoom.Lerp(Vector2.One*desiredZoom,1-Mathf.Exp(-5*(float)delta));
        dialogue.SelectedId=selected;dialogue.Visible=showTalk&&!zen;if(dialogue.Visible)dialogue.QueueRedraw();
        audio.UpdateMix(world,camera,paused,speed,(float)delta);
        uiClock+=delta;if(uiClock>.25){uiClock=0;RefreshHud();}
        if(!smokeTest&&sessionStarted&&!inMenu){saveClock+=delta;if(saveClock>=45){saveClock=0;Save(false);}}
        if(noticeTime>0)noticeTime-=delta;
        SmokeCheck();
    }
    private void StopTracking(){tour=false;follow=false;}
    public override void _UnhandledInput(InputEvent e)
    {
        if(inMenu){if(e is InputEventKey menuKey&&menuKey.Pressed&&!menuKey.Echo&&menuKey.Keycode==Key.Escape&&sessionStarted)BeginSession(false);return;}
        if(e is InputEventKey key&&key.Pressed&&!key.Echo)
        {
            switch(key.Keycode)
            {
                case Key.Space:TogglePause();break;
                case Key.Z:ToggleZen();break;
                case Key.T:ToggleTour();break;
                case Key.F:ToggleFollow();break;
                case Key.M:ToggleSound();break;
                case Key.B:showTalk=!showTalk;Notify(showTalk?"Реплики видны":"Реплики скрыты");break;
                case Key.Escape:if(zen)ToggleZen();else if(mixer.Visible)mixer.Visible=false;else if(selected>=0){selected=-1;follow=false;}else OpenMenu();break;
                case Key.F5:Save(true);break;
                case Key.F9:LoadSaved();break;
                case Key.F11:GetWindow().Mode=GetWindow().Mode==Window.ModeEnum.Fullscreen?Window.ModeEnum.Windowed:Window.ModeEnum.Fullscreen;break;
                default:return;
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(e is InputEventMouseButton mb)
        {
            if(mb.ButtonIndex==MouseButton.Right||mb.ButtonIndex==MouseButton.Middle){dragging=mb.Pressed;if(dragging)StopTracking();}
            if(mb.Pressed&&(mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown))
            {StopTracking();desiredZoom=Mathf.Clamp(desiredZoom*(mb.ButtonIndex==MouseButton.WheelUp?1.15f:1/1.15f),.35f,2.7f);}
            if(mb.Pressed&&mb.ButtonIndex==MouseButton.Left)
            {
                var at=GetGlobalMousePosition();var p=world.People.OrderBy(p=>life.PositionOf(p).DistanceSquaredTo(at)).FirstOrDefault();
                if(p!=null&&life.PositionOf(p).DistanceTo(at)<Math.Max(15,12/camera.Zoom.X)){selected=p.Id;follow=false;}else{selected=-1;follow=false;}
                RefreshHud();
            }
        }
        if(e is InputEventMouseMotion motion&&dragging){focus-=motion.Relative/camera.Zoom.X;}
    }
    private StyleBoxFlat Style(Color color,Color line,int radius=11)
    {
        return new StyleBoxFlat{BgColor=color,BorderColor=line,BorderWidthTop=1,BorderWidthLeft=1,BorderWidthRight=1,BorderWidthBottom=1,CornerRadiusTopLeft=radius,CornerRadiusTopRight=radius,CornerRadiusBottomLeft=radius,CornerRadiusBottomRight=radius,ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=9,ContentMarginBottom=9};
    }
    private PanelContainer Panel(float al,float at,float ar,float ab,float l,float t,float r,float b)
    {
        var p=new PanelContainer{AnchorLeft=al,AnchorTop=at,AnchorRight=ar,AnchorBottom=ab,OffsetLeft=l,OffsetTop=t,OffsetRight=r,OffsetBottom=b,MouseFilter=Control.MouseFilterEnum.Stop};
        p.AddThemeStyleboxOverride("panel",Style(new Color(.09f,.15f,.15f,.94f),new Color(.47f,.59f,.50f,.36f)));hud.AddChild(p);return p;
    }
    private VBoxContainer Column(PanelContainer p,int separation=6)
    {
        var v=new VBoxContainer();v.AddThemeConstantOverride("separation",separation);p.AddChild(v);return v;
    }
    private Label Text(Control parent,string content,int size=15,bool dim=false)
    {
        var l=new Label{Text=content,AutowrapMode=TextServer.AutowrapMode.WordSmart,MouseFilter=Control.MouseFilterEnum.Ignore};
        l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",dim?C("#a7bdb0"):C("#f1e6cd"));parent.AddChild(l);return l;
    }
    private Button Btn(Control parent,string text,Action click,int width=0)
    {
        var b=new Button{Text=text,FocusMode=Control.FocusModeEnum.None,CustomMinimumSize=new Vector2(width,31)};
        b.AddThemeFontSizeOverride("font_size",13);b.AddThemeStyleboxOverride("normal",Style(C("#2b403b"),C("#42594e"),7));b.AddThemeStyleboxOverride("hover",Style(C("#3c564c"),C("#91ae92"),7));b.AddThemeStyleboxOverride("pressed",Style(C("#526f5a"),C("#b2c5a0"),7));b.Pressed+=()=>click();parent.AddChild(b);return b;
    }
    private void CreateHud()
    {
        var layer=new CanvasLayer{Layer=2};AddChild(layer);
        hud=new Control{MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(hud);hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        dialogue=new DialogueOverlay{WorldModel=world,Life=life,Camera=camera,MouseFilter=Control.MouseFilterEnum.Ignore};hud.AddChild(dialogue);dialogue.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var top=Panel(0,0,1,0,16,14,-16,0);var column=Column(top,5);
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",10);column.AddChild(row);
        var title=Text(row,"WILLOW VALLEY  /  0.6.3",19);title.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;
        calendar=Text(row,"",15,true);
        var controls=new HBoxContainer();controls.AddThemeConstantOverride("separation",5);column.AddChild(controls);
        pauseButton=Btn(controls,"Пауза",TogglePause,64);
        foreach(int n in new[]{1,2,5,10}){int value=n;speedButtons[n]=Btn(controls,n+"×",()=>{speed=value;paused=false;RefreshHud();},34);}
        tourButton=Btn(controls,"Камера",ToggleTour,70);Btn(controls,"Дзен",ToggleZen,55);
        soundButton=Btn(controls,"Звук",ToggleSound,60);Btn(controls,"Микшер",()=>mixer.Visible=!mixer.Visible,70);Btn(controls,"Сохранить",()=>Save(true),86);Btn(controls,"Загрузить",LoadSaved,84);Btn(controls,"Меню",OpenMenu,70);
        var left=Column(Panel(0,0,0,0,16,115,275,0));Text(left,"ДОЛИНА",15,true);overview=Text(left,"",15);
        var right=Column(Panel(1,0,1,0,-296,115,-16,0));Text(right,"ИСТОРИЯ ЖИТЕЛЯ",15,true);inspector=Text(right,"",14);followButton=Btn(right,"Следовать за жителем",ToggleFollow);
        var bottom=Column(Panel(0,1,0,1,16,-223,390,-46));Text(bottom,"ХРОНИКА МИРА",14,true);journal=Text(bottom,"",13);journal.CustomMinimumSize=new Vector2(335,100);
        var footer=Column(Panel(0,1,1,1,16,-41,-16,-8),0);status=Text(footer,"",12,true);
        mixer=Panel(.5f,.5f,.5f,.5f,-175,-125,175,0);
        var mix=Column(mixer,8);Text(mix,"ЗВУКОВОЕ ОКРУЖЕНИЕ",16,true);
        AddVolume(mix,"Музыка",audio.Music,value=>audio.Music=value);
        AddVolume(mix,"Природа и погода",audio.Nature,value=>audio.Nature=value);
        AddVolume(mix,"Работа жителей",audio.Work,value=>audio.Work=value);
        Btn(mix,"Закрыть",()=>mixer.Visible=false);mixer.Visible=false;
    }
    private void AddVolume(Control parent,string name,float initial,Action<float> changed)
    {
        var row=new HBoxContainer();parent.AddChild(row);
        var label=Text(row,name,13);label.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;
        var slider=new HSlider{MinValue=0,MaxValue=1,Step=.01,Value=initial,CustomMinimumSize=new Vector2(125,25),FocusMode=Control.FocusModeEnum.None};
        slider.ValueChanged+=value=>changed((float)value);row.AddChild(slider);
    }
    private void RefreshHud()
    {
        if(calendar==null||world==null)return;
        int h=(int)world.Hour,m=(int)((world.Hour-h)*60);
        calendar.Text=$"Год {world.Year}  ·  День {world.Day}  ·  {Words.Seasons[world.Season]}  ·  {h:00}:{m:00}  ·  {Words.WeatherName(world.CurrentWeather)}  {world.Atmosphere.Temperature:+0;-0;0}°C";
        string era=world.Era switch{1=>"Ремесло",2=>"Процветание",_=>"Первые поселения"};
        overview.Text=$"{era}\nПочва: {world.SoilMoisture*100:0}% влаги · Снег: {world.SnowCover*100:0}%\nЖителей: {world.People.Count}   Домов и полей: {world.BuildingCount}\nРождений: {world.Births}   Обменов: {world.Trades}\nРазговоров: {world.TotalConversations}   Троп: {world.VisibleTrails}\nЖивотных: {world.Animals.Count} · Рыба: {world.FishCaught}\n\n"+string.Join("\n\n",world.Villages.Select(v=>$"{v.Name}  ·  {world.Population(v)}/{v.Capacity}\nЕда {v.Get(SimResource.Food):0}  Дерево {v.Get(SimResource.Wood):0}\nКамень {v.Get(SimResource.Stone):0}  Товары {v.Get(SimResource.Goods):0}"+(v.Construction is { } site?$"\nСтройка: {Words.BuildingName(site.Kind)} {site.WorkDone*100/site.WorkRequired}%":"")));
        journal.Text=string.Join("\n",world.Events.Take(3).Select(e=>$"{e.Day} д.  {e.Text}"));
        var p=world.People.Find(p=>p.Id==selected);
        if(p==null){inspector.Text="Выбери жителя на карте, чтобы узнать его характер, занятие и воспоминания.\n\nМир развивается сам. Не нужно никому давать команды.";followButton.Disabled=true;}
        else
        {
            var partner=world.People.Find(q=>q.Id==p.Partner);var talk=world.Conversations.FirstOrDefault(c=>c.Involves(p.Id));string parentNames=string.Join(", ",p.Parents.Select(id=>world.People.Find(q=>q.Id==id)?.Name??"—"));
            inspector.Text=$"{p.Name}, {p.Age} лет  ·  {Words.JobName(p.Job)}\n{world.Villages[p.Village].Name}\n{p.Trait}\n\n{Words.ActivityName(p.Action)}\n{p.DecisionReason}\nДискомфорт от погоды: {p.Exposure:0}%\nСытость {100-p.Hunger:0}%  Энергия {p.Energy:0}%\nЗдоровье {p.Health:0}%  Радость {p.Joy:0}%\nНавык {p.Skill:0.0}  Друзей {p.Friends.Count(f=>f.Value>=36&&world.People.Any(q=>q.Id==f.Key))}\nСемья: {partner?.Name??"—"}"+(parentNames.Length>0?"\nРодители: "+parentNames:"")+$"\nОбщение: {p.SocialNeed:0}% потребность\nЦель: {SocialLife.GoalName(p.Goal)} ({p.GoalProgress}/{SocialLife.Target(p.Goal)})"+(talk!=null?$"\n\nПОСЛЕДНИЙ РАЗГОВОР\n{talk.Speaker}: {talk.Line}\n{talk.Listener}: {talk.Reply}":"")+"\n\nВОСПОМИНАНИЯ\n"+string.Join("\n",p.Memories.Take(2).Select(e=>$"{e.Day} д.  {e.Text}"));followButton.Disabled=false;
        }
        pauseButton.Text=paused?"Продолжить":"Пауза";tourButton.Text=tour?"Камера ✓":"Камера";soundButton.Text=sound?"Звук ✓":"Звук ×";followButton.Text=follow?"Остановить слежение":"Следовать за жителем";
        foreach(var pair in speedButtons)pair.Value.Modulate=pair.Key==speed?C("#f8d9a1"):Colors.White;
        status.Text=noticeTime>0?notice:"WASD / стрелки — камера   ·   ПКМ — перетащить   ·   колесо — масштаб   ·   Z — дзен   ·   T — экскурсия   ·   B — реплики   ·   F11 — весь экран";
    }
    private void TogglePause(){paused=!paused;RefreshHud();}
    private void ToggleZen(){zen=!zen;hud.Visible=!zen;if(zen)mixer.Visible=false;}
    private void ToggleTour(){tour=!tour;follow=false;tourClock=0;RefreshHud();}
    private void ToggleFollow(){if(world.People.Any(p=>p.Id==selected)){follow=!follow;tour=false;desiredZoom=1.55f;}RefreshHud();}
    private void ToggleSound(){sound=!sound;audio.Enabled=sound;RefreshHud();}
    private void Notify(string s){notice=s;noticeTime=5;RefreshHud();}
    private bool Save(bool show)
    {
        try{world.Save(savePath);if(show)Notify("Мир сохранён");return true;}
        catch(Exception ex){Notify("Ошибка сохранения: "+ex.Message);GD.PushWarning(ex.Message);return false;}
    }
    private void LoadSaved()
    {
        try{SetWorld(World.LoadRecovering(savePath,out bool recovered));Notify(recovered?"Мир восстановлен из резервной копии":"Мир загружен");}
        catch(Exception ex){Notify("Не удалось загрузить мир: "+ex.Message);}
    }
    private void NewWorld()
    {
        try{world.Save(savePath+".previous");var next=World.Create(Random.Shared.Next());next.Save(savePath);SetWorld(next);Notify("Новый мир создан. Предыдущий сохранён в world_v060.json.previous.");}
        catch(Exception ex){Notify("Не удалось создать мир: "+ex.Message);}
    }
    public override void _ExitTree(){if(sessionStarted&&world!=null&&savePath.Length>0){try{world.Save(savePath);}catch(Exception ex){GD.PushWarning(ex.Message);}}}
}
