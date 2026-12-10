namespace WillowValley.Core;

public enum LifeGoal { None, HelpVillage, MakeFriends, MasterCraft, Explore, FamilyTime }
public enum TalkTopic { Greeting, Friendship, Family, Festival, Harvest, Rain, Cold, Heat, Supplies, Trade, Craft, Nature }

// Persisted, bounded history. No network or model is required.
public sealed class Conversation
{
    public int Tick { get; set; }
    public int SpeakerId { get; set; }
    public int ListenerId { get; set; }
    public string Speaker { get; set; }="";
    public string Listener { get; set; }="";
    public Cell Location { get; set; }
    public TalkTopic Topic { get; set; }
    public string Line { get; set; }="";
    public string Reply { get; set; }="";
    public bool Involves(int id)=>SpeakerId==id||ListenerId==id;
}

public static class SocialLife
{
    public const int Cooldown=18, HistoryLimit=80, VisibleTicks=14;
    public static bool Available(Person p,int tick)=>p.Health>0&&p.Hunger<55&&p.Energy>25&&p.Exposure<60&&tick-p.LastConversationTick>=Cooldown;
    public static bool CanListen(Person p,int tick)=>Available(p,tick)&&p.PathIndex>=p.Path.Count&&(p.Action is Activity.Social or Activity.Stroll or Activity.Idle);
    public static double SocialChance(Person p)=>Math.Clamp(.06+p.SocialNeed*.004+(p.Trait=="общительный"?.13:p.Trait=="спокойный"?-.03:0),.03,.52);
    public static LifeGoal ChooseGoal(Person p)
    {
        if(p.Job==Job.Child)return LifeGoal.MakeFriends;
        if(p.Partner>0&&p.GoalCompleted%3==1)return LifeGoal.FamilyTime;
        return p.Trait switch
        {
            "общительный"=>p.GoalCompleted%2==0?LifeGoal.MakeFriends:LifeGoal.HelpVillage,
            "любознательный"=>p.Job==Job.Merchant?LifeGoal.Explore:LifeGoal.MasterCraft,
            "трудолюбивый"=>LifeGoal.MasterCraft,
            "бережливый"=>LifeGoal.HelpVillage,
            _=>p.Partner>0?LifeGoal.FamilyTime:LifeGoal.MakeFriends
        };
    }
    public static int Target(LifeGoal goal)=>goal switch{LifeGoal.HelpVillage=>5,LifeGoal.MakeFriends=>3,LifeGoal.MasterCraft=>5,LifeGoal.Explore=>2,LifeGoal.FamilyTime=>3,_=>0};
    public static string GoalName(LifeGoal goal)=>goal switch{LifeGoal.HelpVillage=>"Пополнить запасы деревни",LifeGoal.MakeFriends=>"Больше общаться с соседями",LifeGoal.MasterCraft=>"Совершенствовать мастерство",LifeGoal.Explore=>"Побывать в других поселениях",LifeGoal.FamilyTime=>"Провести время с семьёй",_=>"Выбирает цель"};
    public static string TopicName(TalkTopic topic)=>topic switch{TalkTopic.Greeting=>"Знакомство",TalkTopic.Friendship=>"Дружба",TalkTopic.Family=>"Семья",TalkTopic.Festival=>"Праздник",TalkTopic.Harvest=>"Урожай",TalkTopic.Rain=>"Дождь",TalkTopic.Cold=>"Холода",TalkTopic.Heat=>"Жара",TalkTopic.Supplies=>"Запасы",TalkTopic.Trade=>"Торговля",TalkTopic.Craft=>"Ремесло",_=>"Природа"};
    public static TalkTopic ChooseTopic(Person p,Person q,Village v,int day,int season,Weather weather,double temperature,int population,int affinity)
    {
        if(affinity==0)return TalkTopic.Greeting;
        if(v.FestivalDay==day)return TalkTopic.Festival;
        if(p.Partner==q.Id||p.Parents.Contains(q.Id)||q.Parents.Contains(p.Id))return TalkTopic.Family;
        if(weather is Weather.Rain or Weather.Storm)return TalkTopic.Rain;
        if(temperature<3||weather==Weather.Snow)return TalkTopic.Cold;
        if(temperature>29)return TalkTopic.Heat;
        if(v.Get(Resource.Food)<population*2||v.Get(Resource.Wood)<population)return TalkTopic.Supplies;
        if(season==2&&(p.Job==Job.Farmer||q.Job==Job.Farmer))return TalkTopic.Harvest;
        if(p.Job==Job.Merchant||q.Job==Job.Merchant)return TalkTopic.Trade;
        if(p.Trait=="трудолюбивый"||q.Job==Job.Artisan)return TalkTopic.Craft;
        return affinity>=36?TalkTopic.Friendship:TalkTopic.Nature;
    }
    // Two coherent lines per exchange; variants selected by saved world RNG.
    private static readonly Dictionary<TalkTopic,(string Line,string Reply)[]> Lines=new()
    {
        [TalkTopic.Greeting]=new[]{("Привет! Как тебе наша долина?","Здесь хорошо. Рад знакомству!"),("Добрый день! Давно здесь живёшь?","Как приятно встретить соседа!")},
        [TalkTopic.Friendship]=new[]{("Хорошо снова тебя увидеть.","И мне! Давай чаще встречаться."),("Как насчёт прогулки после работы?","Отличная мысль, буду рад!")},
        [TalkTopic.Family]=new[]{("Давай вечером побудем вместе.","С удовольствием. Скорее бы вечер!"),("Как хорошо, что мы рядом.","Да, дома всегда теплее.")},
        [TalkTopic.Festival]=new[]{("Сегодня в деревне праздник!","Пойдём посмотрим, что там."),("Какой славный день для праздника.","Здорово собраться всем вместе!")},
        [TalkTopic.Harvest]=new[]{("Пора собрать урожай до холодов.","Согласен. Зимой пригодятся запасы."),("Осень в самом разгаре.","Пусть кладовые будут полными.")},
        [TalkTopic.Rain]=new[]{("Дождь сегодня не унимается.","Лучше немного побыть под крышей."),("Слышишь, как дождь стучит?","После дождя будет свежо.")},
        [TalkTopic.Cold]=new[]{("Как же сегодня холодно!","Пора согреться. Береги себя."),("Надо беречь дрова до весны.","Тёплый дом сейчас самое то.")},
        [TalkTopic.Heat]=new[]{("Сегодня слишком жарко работать.","В тени будет гораздо приятнее."),("Может, передохнём в прохладе?","Да, надо набраться сил.")},
        [TalkTopic.Supplies]=new[]{("Надо пополнить наши запасы.","Вместе справимся, не переживай."),("Хорошо бы позаботиться о кладовых.","Да, лучше подготовиться заранее.")},
        [TalkTopic.Trade]=new[]{("Интересно, что нового у соседей?","Хорошо бы узнать при встрече."),("Торговые тропы связывают деревни.","Да, вместе жить гораздо легче.")},
        [TalkTopic.Craft]=new[]{("Хочется освоить что-то новое.","Практика и терпение помогут."),("Каждый день учусь понемногу.","Главное — не спешить.")},
        [TalkTopic.Nature]=new[]{("Как красиво вокруг сегодня.","Хочется остановиться и посмотреть."),("Мне нравится тишина долины.","Да, здесь легко дышится.")}
    };
    public static (string Line,string Reply) Exchange(TalkTopic topic,int variant)
    {
        var lines=Lines[topic];return lines[(variant&int.MaxValue)%lines.Length];
    }
}
