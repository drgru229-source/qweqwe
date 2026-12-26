using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Animation;
namespace Ghost {
internal partial class Main {
 internal Window Splash(){
  var logo=new Image{Source=IconSource,Width=194,Height=194,RenderTransformOrigin=new Point(.5,.5)};
  RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
  var splash=new Window{
   Width=248,Height=248,WindowStyle=WindowStyle.None,AllowsTransparency=true,
   Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
   WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=logo,Title="GhostInput",Icon=IconSource
  };
  var scale=new ScaleTransform(.76,.76);logo.RenderTransform=scale;
  logo.Opacity=0;
  splash.Loaded+=(sender,args)=>{
   var zoom=new DoubleAnimationUsingKeyFrames();
   zoom.KeyFrames.Add(new LinearDoubleKeyFrame(.76,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   zoom.KeyFrames.Add(new SplineDoubleKeyFrame(1.035,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(440)),new KeySpline(.18,.75,.22,1)));
   zoom.KeyFrames.Add(new SplineDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(680)),new KeySpline(.2,.6,.35,1)));
   zoom.KeyFrames.Add(new SplineDoubleKeyFrame(.92,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1080)),new KeySpline(.5,0,.8,.5)));
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,zoom);scale.BeginAnimation(ScaleTransform.ScaleYProperty,zoom);
   var alpha=new DoubleAnimationUsingKeyFrames();
   alpha.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(210))));
   alpha.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(855))));
   alpha.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1080))));
   alpha.Completed+=(s,e)=>{if(splash.IsVisible)splash.Close();};
   logo.BeginAnimation(OpacityProperty,alpha);
  };
  return splash;
 }
 internal void RunApp(Application app){
  app.MainWindow=this;
  if(!animations||Environment.GetCommandLineArgs().Length>1){app.Run(this);return;}
  app.ShutdownMode=ShutdownMode.OnMainWindowClose;
  var splash=Splash();
  splash.Closed+=(s,e)=>{if(!app.Dispatcher.HasShutdownStarted)Show();};
  app.Run(splash);
 }
}
}
