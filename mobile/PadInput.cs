namespace XLGIOS;

internal static class DialogueChoice
{
    internal static int Move(int index,int count,int direction)
    {
        if(count<1)return -1;
        if(index<0||index>=count)return 0;
        return Math.Clamp(index+(direction is 0 or 3?-1:1),0,count-1);
    }
    internal static bool CanConfirm(int index,int count,int id)=>index>=0&&index<count&&index==id;
}

internal static class SkipPolicy
{
    internal static bool CanSkipEvent(bool running,bool skippable,bool skipped,bool choosing,bool otherMenu)
        =>running&&skippable&&!skipped&&!choosing&&!otherMenu;

    internal static bool SameScene(object? shown,object? current,object? previous)
        =>shown!=null&&ReferenceEquals(shown,current)&&!ReferenceEquals(previous,current);
}

internal static class TouchZones
{
    // Prefer a direct hit on the smallest region. Allow a short halo for tiny
    // markers but never jump across a blank area of the map.
    internal static double MapHit(double px,double py,double x,double y,double w,double h)
    {
        if(w<=0||h<=0)return double.PositiveInfinity;
        double dx=Math.Max(0,Math.Abs(px-x-w/2)-w/2);
        double dy=Math.Max(0,Math.Abs(py-y-h/2)-h/2);
        double dist=dx*dx+dy*dy;
        if(dist>100)return double.PositiveInfinity;
        return dist==0?w*h:1000000+dist;
    }
    internal static double DirectionCost(double dx,double dy,int direction)
    {
        double along=direction switch{0=>-dy,1=>dx,2=>dy,_=>-dx};
        if(along<=0)return double.PositiveInfinity;
        double side=direction%2==0?dx:dy;
        return along*along+side*side*4;
    }
}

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

internal sealed class ToolSelection
{
    int slot=-1;
    long expires;
    internal int Target(long now)=>now<expires?slot:-1;
    internal void Clear()=>slot=-1;
    internal void Request(int current,int? direct,int step,long now)
    {
        int previous=Target(now);
        slot=direct??PadInput<int>.Slot(previous>=0?previous:current,step);
        expires=now+1250;
    }
    internal static int Lift(double bottomInset,double gameHeight,double points,double scale)
    {
        if(points<=0||scale<=0||gameHeight<=0)return 0;
        // Leave a margin even while iOS temporarily hides its home indicator.
        return (int)Math.Ceiling(Math.Max(27,bottomInset+8)*gameHeight/(points*scale));
    }
}
