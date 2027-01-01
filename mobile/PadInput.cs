namespace XLGIOS;

// UIKit can deliver a complete touch between two SMAPI updates. Preserve a
// single tick for a quick tap, while cancellation drops it immediately.
internal sealed class PadInput<T> where T:notnull
{
    readonly HashSet<T> held=new(),pending=new();
    internal bool Active=>held.Count>0||pending.Count>0;
    internal void Down(T key){held.Add(key);pending.Add(key);}
    internal void Up(T key)=>held.Remove(key);
    internal void Cancel(T key){held.Remove(key);pending.Remove(key);}
    internal void Clear(){held.Clear();pending.Clear();}
    internal void Tick(Action<T> press)
    {
        foreach(var key in held)press(key);
        foreach(var key in pending)if(!held.Contains(key))press(key);
        pending.Clear();
    }
    internal static int Slot(int index,int step)=>(12+index+step)%12;
}
