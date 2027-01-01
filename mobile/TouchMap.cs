using CoreGraphics;
using StardewValley;
using StardewValley.Menus;
using UIKit;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    MapPage? activeMap;
    UILabel? mapTip;
    string lastTip="";
    static MapPage? CurrentMap=>Page(Screen) as MapPage;

    void RemoveMapTip(){
        mapTip?.RemoveFromSuperview();mapTip=null;
        lastTip="";
    }
    void MountMap(MapPage map)
    {
        // The PC page changes back to the previous tab on a click in empty
        // space. Only this page consumes raw taps; the dock stays in front.
        var surface=new UIView(game!.Bounds){BackgroundColor=UIColor.Clear};
        surface.AddGestureRecognizer(new UITapGestureRecognizer(tap=>Guard(()=>{
            if(CurrentMap!=map)return;
            var p=tap.LocationInView(surface);
            ClickableComponent? hit=null;
            double best=double.PositiveInfinity;
            foreach(var point in map.points.Values){
                if(!Selectable(point))continue;
                var r=ToPoints(point.bounds);
                double cost=TouchZones.MapHit((double)p.X,(double)p.Y,(double)r.X,(double)r.Y,
                    (double)r.Width,(double)r.Height);
                if(cost<best){best=cost;hit=point;}
            }
            if(hit!=null){
                map.currentlySnappedComponent=hit;
                TrackFocus();
                trace("Map tap: selected");
            }else trace("Map tap: empty");
        })));
        AddDock(surface);
        trace($"Map loaded: {map.points.Count} locations");
    }
    void ShowMapTip(MapPage map,ClickableComponent choice,CGRect rect)
    {
        if(game==null)return;
        // Get labels from the live map including mod-added regions. Don't
        // display an internal asset ID as a location description.
        string text=(choice.label??"").Trim().Replace("^","\n");
        if(string.IsNullOrWhiteSpace(text)){
            var pt=choice.bounds.Center;
            map.performHoverAction(pt.X,pt.Y);
            text=(map.hoverText??"").Trim();
        }
        map.hoverText="";
        if(text.Length==0){RemoveMapTip();return;}
        if(mapTip!=null&&lastTip==text&&frame==rect)return;
        if(mapTip==null){
            mapTip=new UILabel{BackgroundColor=UIColor.FromRGBA(34,27,22,240),
                TextColor=UIColor.FromRGB(255,242,203),Font=UIFont.BoldSystemFontOfSize(14),
                TextAlignment=UITextAlignment.Center,Lines=0,UserInteractionEnabled=false,ClipsToBounds=true};
            mapTip.Layer.CornerRadius=10;
            mapTip.Layer.BorderWidth=1;
            mapTip.Layer.BorderColor=UIColor.FromRGB(247,195,72).CGColor;
            game.AddSubview(mapTip);
        }
        mapTip.Text=text;lastTip=text;
        var safe=game.SafeAreaInsets;
        double left=(double)safe.Left+8,right=(double)(game.Bounds.Width-safe.Right)-8;
        double bottom=(double)(game.Bounds.Height-safe.Bottom)-8;
        double maxWidth=Math.Min(288,right-left);
        var size=mapTip.SizeThatFits(new CGSize(maxWidth-24,132));
        double width=Math.Clamp((double)size.Width+24,Math.Min(94,maxWidth),maxWidth);
        double height=Math.Min(150,Math.Max(36,(double)size.Height+16));
        double x=Math.Clamp((double)rect.GetMidX()-width/2,left,Math.Max(left,right-width));
        double y=(double)rect.Y-height-12;
        if(y<58)y=(double)rect.GetMaxY()+12;
        y=Math.Clamp(y,56,Math.Max(56,bottom-height));
        mapTip.Frame=new CGRect(x,y,width,height);
    }
    void NavigateMap(MapPage map,ClickableComponent? before,int direction)
    {
        if(direction<4){
            map.applyMovementKey(direction);
            var next=map.getCurrentlySnappedComponent();
            // Some mod points have no neighbour IDs. Use the closest visible
            // point in the requested direction when navigation hits a dead end.
            if(before!=null&&(!Selectable(next)||next==before)){
                var c=before.bounds.Center;
                double best=double.PositiveInfinity;
                ClickableComponent dest=before;
                foreach(var candidate in map.points.Values){
                    if(!Selectable(candidate)||candidate==before)continue;
                    var target=candidate.bounds.Center;
                    double cost=TouchZones.DirectionCost(target.X-c.X,target.Y-c.Y,direction);
                    if(cost<best){best=cost;dest=candidate;}
                }
                map.currentlySnappedComponent=dest;
            }
        }
        TrackFocus();
    }
}
