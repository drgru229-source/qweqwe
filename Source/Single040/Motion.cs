using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;

namespace Ghost {
internal partial class Main {
 // Keep the frame still. Only the changing layer moves in its clipped viewport.
 int lastPage=-1;
 internal const int NavStep=47;
 int CurrentPage=>winUtilPage?3:activationPage?9:power?8:nvidia?5:policy?7:home?0:timerPage?6:network?4:gaming?2:1;
 Canvas shell,stage;
 int frameTheme=-1;
 bool frameLight,frameGlass;
 internal Border navMark;
 readonly TextBlock[] navText=new TextBlock[13],navIcon=new TextBlock[13];
 readonly Border[] windowsIcon=new Border[4];
 internal bool animations=true;
 bool CanMove=>IsLoaded&&animations;
 static Duration Ms(int ms)=>new Duration(TimeSpan.FromMilliseconds(ms));
 static DoubleAnimation Ease(double from,double to,int duration,int delay=0){
  return new DoubleAnimation(from,to,Ms(duration)){
   BeginTime=TimeSpan.FromMilliseconds(delay),
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  };
 }
 // The indicator starts at its actual on-screen position even if a click interrupts a glide.
 static void Glide(Animatable target,DependencyProperty property,double end,int duration){
  double start=(double)target.GetValue(property);
  target.BeginAnimation(property,null);
  if(duration==0||Math.Abs(end-start)<.01){target.SetValue(property,end);return;}
  target.SetValue(property,start);
  var motion=new DoubleAnimationUsingKeyFrames{Duration=Ms(duration),FillBehavior=FillBehavior.HoldEnd};
  motion.KeyFrames.Add(new LinearDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
  motion.KeyFrames.Add(new SplineDoubleKeyFrame(end,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration)),new KeySpline(.24,.12,.20,1)));
  target.BeginAnimation(property,motion);
 }
 // Some desktop sessions present hardware frames in bursts. Limit the fallback to this window.
 bool watchingFrames;
 int slowFrames;
 readonly System.Diagnostics.Stopwatch frameTime=new System.Diagnostics.Stopwatch();
 long lastFrame;
 void WatchFrames(){
  if(!IsVisible||WindowState==WindowState.Minimized||watchingFrames)return;
  var source=PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
  if(source?.CompositionTarget==null||source.CompositionTarget.RenderMode==System.Windows.Interop.RenderMode.SoftwareOnly)return;
  slowFrames=0;lastFrame=-1;frameTime.Restart();watchingFrames=true;
  CompositionTarget.Rendering+=CheckFrame;
 }
 void EndWatch(){
  if(!watchingFrames)return;
  CompositionTarget.Rendering-=CheckFrame;
  frameTime.Stop();watchingFrames=false;
 }
 void CheckFrame(object sender,EventArgs args){
  long now=frameTime.ElapsedMilliseconds;
  if(!IsVisible||WindowState==WindowState.Minimized){EndWatch();return;}
  if(lastFrame>=0&&now-lastFrame>=140&&now-lastFrame<650)slowFrames++;
  lastFrame=now;
  if(now<430)return;
  EndWatch();
  var source=PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
  if(slowFrames>=2&&source?.CompositionTarget!=null)
   source.CompositionTarget.RenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
 }
 void Transition(Canvas host,Canvas previous,Canvas next,int direction,bool horizontal=false){
  // Keep at most one retiring page. A rapid third click must not revive the first one.
  for(int i=host.Children.Count-1;i>=0;i--){
   var child=host.Children[i];
   if(child!=next&&(direction==0||child!=previous))host.Children.RemoveAt(i);
  }
  if(direction==0||previous==null)return;
  WatchFrames();
  previous.IsHitTestVisible=false;
  previous.CacheMode=new BitmapCache(1);
  previous.IsEnabled=false;
  var axis=horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty;
  double distance=direction*(horizontal?14:10);
  var shift=previous.RenderTransform as TranslateTransform;
  if(shift==null||shift.IsFrozen)previous.RenderTransform=shift=new TranslateTransform();
  double oldOffset=(double)shift.GetValue(axis),oldOpacity=previous.Opacity;
  int exit=horizontal?80:96;
  if(oldOpacity<.05){
   host.Children.Remove(previous);
   exit=0;
  }else{
   var fade=Ease(oldOpacity,0,exit);
   fade.FillBehavior=FillBehavior.HoldEnd;
   fade.Completed+=(s,e)=>{if(previous.Parent==host)host.Children.Remove(previous);};
   previous.BeginAnimation(OpacityProperty,fade);
   shift.BeginAnimation(axis,Ease(oldOffset,oldOffset-distance*.68,exit+12));
  }
  var enter=new TranslateTransform();
  next.Opacity=0;
  next.RenderTransform=enter;
  // Delay the reveal slightly so outgoing and incoming text never compete.
  int delay=exit*2/3;
  int total=delay+(horizontal?190:222);
  var reveal=new DoubleAnimationUsingKeyFrames{Duration=Ms(total),FillBehavior=FillBehavior.HoldEnd};
  reveal.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
  if(delay>0)reveal.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
  reveal.KeyFrames.Add(new SplineDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(total)),new KeySpline(.18,.58,.32,1)));
  next.CacheMode=new BitmapCache(1);
  reveal.Completed+=(s,e)=>{if(next.Parent==host&&next.IsHitTestVisible)next.CacheMode=null;};
  next.BeginAnimation(OpacityProperty,reveal);
  enter.BeginAnimation(axis,Ease(distance,0,horizontal?224:255,delay));
 }
 void SelectNav(int current,bool animate){
  var shift=(TranslateTransform)navMark.RenderTransform;
  double y=NavStep*current;
  int ms=animate?(int)Math.Min(440,310+Math.Abs(shift.Y-y)*.38):0;
  Glide(shift,TranslateTransform.YProperty,y,ms);
  for(int i=0;i<tabs.Length;i++){
   bool selected=i==current;
   navText[i].FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
   navText[i].Foreground=B(selected?ink:sub);
   string color=selected?(light?"#863188":"#D9C6FF"):ink;
   if(i==1){
    foreach(var tile in windowsIcon){
     tile.Background=B(selected?color:"Transparent");
     tile.BorderBrush=B(selected?"Transparent":ink);
    }
   }else navIcon[i].Foreground=B(color);
  }
 }
}
}
