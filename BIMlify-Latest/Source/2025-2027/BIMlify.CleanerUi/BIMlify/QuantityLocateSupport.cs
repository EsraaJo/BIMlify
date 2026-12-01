using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
namespace BIMlify {public static class QuantityLocateSupport {
 [ThreadStatic]static string result;
 public static string LastResult {get{return result;}}
 public static void ShowElements(UIDocument ui,ICollection<ElementId> ids){
  result="NO_GEOMETRY";if(ui==null||ids==null||ids.Count==0)return;
  var doc=ui.Document;bool geometry=false;
  foreach(var id in ids){try{var e=doc.GetElement(id);if(e!=null&&!(e is ElementType)&&e.get_BoundingBox(null)!=null)geometry=true;}catch{}}
  foreach(var window in ui.GetOpenUIViews().OrderByDescending(w=>w.ViewId.Equals(ui.ActiveView.Id))){
   try{var view=doc.GetElement(window.ViewId) as View;if(view==null||view.IsTemplate||!FilteredElementCollector.IsViewValidForElementIteration(doc,view.Id))continue;
    HashSet<ElementId> visible;using(var collector=new FilteredElementCollector(doc,view.Id))visible=new HashSet<ElementId>(collector.ToElementIds());
    XYZ min=null,max=null;
    foreach(var id in ids){if(!visible.Contains(id))continue;var e=doc.GetElement(id);if(e==null||e is ElementType)continue;var box=e.get_BoundingBox(view)??e.get_BoundingBox(null);if(box==null)continue;geometry=true;
     for(int mask=0;mask<8;mask++){var p=box.Transform.OfPoint(new XYZ((mask&1)==0?box.Min.X:box.Max.X,(mask&2)==0?box.Min.Y:box.Max.Y,(mask&4)==0?box.Min.Z:box.Max.Z));min=min==null?p:new XYZ(Math.Min(min.X,p.X),Math.Min(min.Y,p.Y),Math.Min(min.Z,p.Z));max=max==null?p:new XYZ(Math.Max(max.X,p.X),Math.Max(max.Y,p.Y),Math.Max(max.Z,p.Z));}
    }
    if(min==null)continue;double pad=Math.Max(0.5,min.DistanceTo(max)*0.08);var extra=new XYZ(pad,pad,pad);if(!ui.ActiveView.Id.Equals(view.Id))ui.ActiveView=view;window.ZoomAndCenterRectangle(min-extra,max+extra);result="ZOOMED";return;
   }catch{ }
  }
  result=geometry?"NOT_VISIBLE":"NO_GEOMETRY";
 }
}}
