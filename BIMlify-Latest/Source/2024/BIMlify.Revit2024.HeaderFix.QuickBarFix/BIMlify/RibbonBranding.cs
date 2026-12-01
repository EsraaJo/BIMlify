using System;
using System.Collections;
using System.Reflection;
using System.Windows.Media;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
namespace BIMlify {
 public static class RibbonBranding {
  public static void Initialize(UIControlledApplication app) {
   if(!Apply()) app.Idling += OnIdle;
  }
  static void OnIdle(object sender, IdlingEventArgs args) {
   if(Apply()) { UIApplication app=sender as UIApplication; if(app!=null)app.Idling-=OnIdle; }
  }
  static bool Apply() {
   try {
    Type manager=Type.GetType("Autodesk.Windows.ComponentManager, AdWindows");
    object ribbon=manager.GetProperty("Ribbon",BindingFlags.Static|BindingFlags.Public).GetValue(null,null);
    if(ribbon==null)return false;
    foreach(object tab in (IEnumerable)ribbon.GetType().GetProperty("Tabs").GetValue(ribbon,null)) {
     if(Convert.ToString(tab.GetType().GetProperty("Title").GetValue(tab,null))!="BIMlify")continue;
     foreach(object panel in (IEnumerable)tab.GetType().GetProperty("Panels").GetValue(tab,null)) {
      object source=panel.GetType().GetProperty("Source").GetValue(panel,null);
      if(source==null || Convert.ToString(source.GetType().GetProperty("Title").GetValue(source,null))!="BIMlify Tools")continue;
      // Light BIMlify gold for the BIMlify Tools title strip.
      SolidColorBrush gold=new SolidColorBrush(Color.FromRgb(255, 241, 194)); gold.Freeze();
      panel.GetType().GetProperty("CustomPanelTitleBarBackground").SetValue(panel,gold,null);
      return true;
     }
    }
   }catch { }
   return false;
  }
 }
}
