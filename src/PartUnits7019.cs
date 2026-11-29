using System;using System.Linq;using System.Collections.Generic;

namespace GearLab {

 // 7.0.19: «узел» детали для дерева компонентов, выделения и перемещения мышью.
 // Подшипник (кольца, шарики, сепаратор из BearingDetail) — один узел с ид исходной опоры; приливы, которые печатаются
 // заодно с деталью (PrintWith), — один узел с ней; все тела мотора из STEP — один узел «мотор».
 public static class PartUnits {
  public static string Key(CadPart p){if(p==null)return null;if(p.BearingSource!=null)return p.BearingSource.Id;if(!string.IsNullOrEmpty(p.PrintWith))return p.PrintWith;if(p.Reference){int i=p.Id.IndexOf("MOTOR_REFERENCE",StringComparison.Ordinal);if(i>=0)return p.Id.Substring(0,i+15);}return p.Id;}
  // Деталь-«лицо» узла: сама опора (если она есть в сборке), деталь-хозяин приливов или первый член узла.
  public static CadPart Leader(IEnumerable<CadPart> members){var list=members.ToList();var first=list[0];if(first.BearingSource!=null)return first.BearingSource;string key=Key(first);return list.FirstOrDefault(q=>q.Id==key)??list.FirstOrDefault(q=>q.Reference&&q.MeshOverride!=null&&MotorStepModel.Index(q)==0)??first;}
  public static string Label(IEnumerable<CadPart> members){var list=members.ToList();var lead=Leader(list);if(list.Count==1)return lead.Label;if(list[0].BearingSource!=null)return lead.Label+" · подшипник целиком ("+list.Count+" эл.)";if(list.Any(q=>q.Reference))return "Мотор NEMA 17 (STEP) · "+list.Count+" тел";return lead.Label+" + "+(list.Count-1)+" прилив."+" (одна печатная деталь)";}
 }
}
