using System;using System.Drawing;using System.Windows.Forms;
namespace GearLab {
 public static class InterfaceFields {
  // Existing fields and commit handlers stay intact; these methods attach presentation only.
  public static ReducerParameterRow Number(SafeNumber number,string caption,int width,string unit=null){var row=new ReducerParameterRow(caption,unit){Width=width};row.Controls.Add(number);number.TextChanged+=(s,e)=>{decimal value;row.SetIssue(number.TryRead(out value)?"":"Введите число "+number.Minimum+"…"+number.Maximum+"; знаков после запятой — не более "+number.DecimalPlaces+".");};row.Arrange(width,false);return row;}
  public static ReducerParameterRow Expression(TextBox box,string caption,int width,Func<bool> valid){var row=new ReducerParameterRow(caption){Width=width};box.TextAlign=HorizontalAlignment.Right;box.AccessibleName=caption;row.Controls.Add(box);box.TextChanged+=(s,e)=>row.SetIssue(valid()?"":"Проверьте число или выражение.");row.Arrange(width,false);return row;}
 }
}
