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

internal static class FieldLayout
{
    internal static (double X,double Y,double W,double H) Fit(double cx,double cy,double w,double h,
        double left,double top,double right,double bottom)
    {
        w=Math.Min(Math.Max(112,w),Math.Max(1,right-left));
        h=Math.Min(Math.Clamp(h,32,48),Math.Max(1,bottom-top));
        return (Math.Clamp(cx-w/2,left,Math.Max(left,right-w)),
            Math.Clamp(cy-h/2,top,Math.Max(top,bottom-h)),w,h);
    }
}

internal static class ColorInput
{
    internal static int DragValue(double x,double width)=>
        (int)Math.Round(100*Math.Clamp(x/Math.Max(width,1),0,1),MidpointRounding.AwayFromZero);
    internal static int Step(int value,int direction,long durationMs)=>
        Math.Clamp(value+direction*(durationMs>=1100?3:1),0,100);
}
