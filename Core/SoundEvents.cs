namespace WillowValley.Core;

// Presentation events are transient: never part of a save or of the simulation RNG.
public enum SoundKind { Axe, Stone, Build, Craft, Farm, Step, Bird, Sheep, Hen, Fish }
public readonly record struct SoundEvent(SoundKind Kind, Cell Position, int Tick);
public sealed class SoundBuffer
{
    public const int Limit=192;
    private readonly Queue<SoundEvent> events=new();
    public void Emit(SoundEvent value)
    {
        if(events.Count>=Limit)events.Dequeue();
        events.Enqueue(value);
    }
    public SoundEvent[] Drain()
    {
        var snapshot=events.ToArray();events.Clear();return snapshot;
    }
}
