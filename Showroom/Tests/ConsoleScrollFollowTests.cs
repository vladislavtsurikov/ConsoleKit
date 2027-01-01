using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VladislavTsurikov.Abberia.Theming.Engine;
using VladislavTsurikov.ThemeKit.Editor;
using VladislavTsurikov.ThemeKit.Editor.Documents;
using VladislavTsurikov.ThemeKit.Schema;
using VladislavTsurikov.ThemeKit.Schema.Themes;
using VladislavTsurikov.ConsoleKit.Abberia;
using VladislavTsurikov.ConsoleKit.Avalonia.ViewModels;
using VladislavTsurikov.ConsoleKit.Core;
namespace VladislavTsurikov.ConsoleKit.Showroom.Tests;
public sealed class ConsoleScrollFollowTests
{
 [AvaloniaFact] public void ActualWheelThumbAndProgrammaticScrollRespectTailIntent()
 {
   var session=ThemeEditorView.CreateSession(ThemeLibrary.Embedded,ThemeManager.CreateDefault().Apply);
   var failures=new List<string>();
   foreach(string theme in new[]{BuiltInThemeDocuments.AbberiaUIDarkThemeName,BuiltInThemeDocuments.AbberiaUILightThemeName})
   {
     session.SelectTheme(theme);
     using var hub=new LogHub();
     using var model=new ConsoleViewModel(hub);
     var panel=new ConsolePanel{DataContext=model};
     var window=new Window{Width=940,Height=680,Content=panel};
     int number=0;
     try{
       window.Show();Settle(window);
       var list=panel.GetVisualDescendants().OfType<ListBox>().Single(v=>v.Name=="LogEntriesListBox");
       var scroll=list.GetVisualDescendants().OfType<ScrollViewer>().First();
       double Distance()=>scroll.Extent.Height-scroll.Viewport.Height-scroll.Offset.Y;
       void Append(int count){
         for(int i=0;i<count;i++)hub.Write(LogEntry.Create(DateTimeOffset.UnixEpoch,LogEntryLevel.Information,"fixture",$"Fixture log {++number:D3}"));
         model.Refresh();Settle(window);
       }
       void Pinned(double expected,string stage){
         if(Math.Abs(scroll.Offset.Y-expected)>1.1)failures.Add($"{theme} {stage}: expected {expected:F1}, actual {scroll.Offset.Y:F1}");
       }
       void AtTail(string stage){if(Distance()>4.5)failures.Add($"{theme} {stage}: distance {Distance():F1}");}
       Append(120);AtTail("initial following");
       list.ScrollIntoView(model.Entries.Last());Settle(window);
       var point=scroll.TranslatePoint(new Point(scroll.Bounds.Width/2,80),window)!.Value;
       double tail=scroll.Offset.Y;
       window.MouseWheel(point,new Vector(0,8),RawInputModifiers.None);Settle(window);
       Assert.True(scroll.Offset.Y<tail);
       var row=list.GetVisualDescendants().OfType<ListBoxItem>().First(r=>r.DataContext is LogEntryItemViewModel && r.TranslatePoint(new Point(r.Bounds.Width/2,r.Bounds.Height/2),scroll) is Point p && p.Y>1 && p.Y<scroll.Bounds.Height);
       Click(window,row);var selected=Assert.IsType<LogEntryItemViewModel>(model.SelectedEntry);
       double pinned=scroll.Offset.Y;
       Append(20);Pinned(pinned,"wheel pin");Assert.Same(selected,model.SelectedEntry);

       window.MouseWheel(point,new Vector(0,-100),RawInputModifiers.None);Settle(window);
       AtTail("wheel down");
       Append(20);AtTail("wheel resumed tail");
       scroll.Offset=new Vector(scroll.Offset.X,Math.Max(0,scroll.Extent.Height-scroll.Viewport.Height)*0.45);Settle(window);
       pinned=scroll.Offset.Y;Append(10);Pinned(pinned,"programmatic pin");
       model.Refresh();Settle(window);Pinned(pinned,"no-op reload");
       scroll.Offset=new Vector(scroll.Offset.X,Math.Max(0,scroll.Extent.Height-scroll.Viewport.Height));Settle(window);
       Append(10);AtTail("programmatic resumed tail");
       var bar=scroll.GetVisualDescendants().OfType<ScrollBar>().Single(s=>s.Orientation==Orientation.Vertical);
       var hover=bar.TranslatePoint(new Point(bar.Bounds.Width/2,80),window)!.Value;
       window.MouseMove(hover,RawInputModifiers.None);Settle(window);
       var thumb=bar.GetVisualDescendants().OfType<Thumb>().First(t=>t.IsEffectivelyVisible && t.Bounds.Height>0);
       var thumbPoint=thumb.TranslatePoint(new Point(thumb.Bounds.Width/2,thumb.Bounds.Height/2),window)!.Value;
       tail=scroll.Offset.Y;
       window.MouseDown(thumbPoint,MouseButton.Left);
       window.MouseMove(thumbPoint-new Vector(0,50),RawInputModifiers.LeftMouseButton);
       window.MouseUp(thumbPoint-new Vector(0,50),MouseButton.Left);Settle(window);
       Assert.True(scroll.Offset.Y<tail,$"drag did not scroll: {tail} -> {scroll.Offset.Y}");
       pinned=scroll.Offset.Y;Append(10);Pinned(pinned,"scrollbar drag pin");
       Assert.Same(selected,model.SelectedEntry);
       window.MouseMove(hover,RawInputModifiers.None);Settle(window);
       thumb=bar.GetVisualDescendants().OfType<Thumb>().First(t=>t.IsEffectivelyVisible && t.Bounds.Height>0);
       thumbPoint=thumb.TranslatePoint(new Point(thumb.Bounds.Width/2,thumb.Bounds.Height/2),window)!.Value;
       var bottomPoint=bar.TranslatePoint(new Point(bar.Bounds.Width/2,bar.Bounds.Height-1),window)!.Value;
       window.MouseDown(thumbPoint,MouseButton.Left);
       window.MouseMove(bottomPoint,RawInputModifiers.LeftMouseButton);
       window.MouseUp(bottomPoint,MouseButton.Left);Settle(window);
       AtTail("drag down");
       Append(10);AtTail("tail resumes by thumb");
       window.MouseWheel(point,new Vector(0,-100),RawInputModifiers.None);Settle(window);
       Append(10);AtTail("tail resumes after drag");
     }finally{window.Close();}
   }
   Assert.Empty(failures);
 }
 private static void Settle(Window w){Dispatcher.UIThread.RunJobs();w.UpdateLayout();Dispatcher.UIThread.RunJobs();w.UpdateLayout();}
 private static void Click(Window w,Control c){var p=c.TranslatePoint(new Point(c.Bounds.Width/2,c.Bounds.Height/2),w)!.Value;w.MouseDown(p,MouseButton.Left);w.MouseUp(p,MouseButton.Left);Settle(w);}
}
