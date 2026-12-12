using System;using System.Linq;using System.Drawing;using System.Text.RegularExpressions;using System.Windows.Forms;
namespace GearLab {
 // Retains SafeNumber and the original, localized caption/accessibility text.
 // Only presentation changes: a separate unit and a message below the field.
 public sealed class ReducerParameterRow:Panel {
  sealed class CaptionLabel:Label {
   protected override void OnPaint(PaintEventArgs e){string caption,unit;Split(Text,out caption,out unit);TextRenderer.DrawText(e.Graphics,caption,Font,ClientRectangle,Enabled?ForeColor:UiPalette.Get("Muted"),TextFormatFlags.WordBreak|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);}
  }
  public readonly Label Caption=new CaptionLabel(),Unit=new Label();
  public readonly StatusLabel Issue=new StatusLabel{Status="Error",AutoSize=false};
  bool scales,arranging;readonly string explicitUnit;public bool GeometryIssue{get;private set;}
  public ReducerParameterRow(string text,string explicitUnit=null){this.explicitUnit=explicitUnit;Width=286;Height=44;Margin=new Padding(0,0,0,4);Caption.Text=text;Caption.Font=new Font("Segoe UI",9);Unit.Tag="muted";Unit.TextAlign=ContentAlignment.MiddleLeft;Unit.Font=new Font("Segoe UI",8.5f);Issue.Font=new Font("Segoe UI",8.5f);Issue.Visible=false;Controls.Add(Caption);Controls.Add(Unit);Controls.Add(Issue);Caption.TextChanged+=(s,e)=>Arrange(Width,scales);SizeChanged+=(s,e)=>Arrange(Width,scales);}
  static readonly Regex Units=new Regex(@",\s*(об/мин|rpm|Н·м|N·m|МПа|MPa|мм/с|mm/s|мм|mm|кг|kg|шт\.|pcs\.?|с|s|Н|N|%|°)(?=\s|$)",RegexOptions.Compiled);
  static void Split(string text,out string caption,out string unit){text=text??"";var m=Units.Match(text);caption=m.Success?(text.Substring(0,m.Index)+text.Substring(m.Index+m.Length)).Trim():text;unit=m.Success?m.Groups[1].Value:"";}
  public string UnitText{get{string caption,unit;Split(Caption.Text,out caption,out unit);return unit.Length>0?unit:I18n.T(explicitUnit??"");}}
  public void SetIssue(string text,bool geometry=false){text=text??"";if(Issue.Text==text&&GeometryIssue==geometry)return;GeometryIssue=geometry;Issue.Text=text;Issue.Visible=text.Length>0;Arrange(Width,scales);Invalidate();}
  public void Arrange(int width,bool showScales){if(arranging)return;arranging=true;try{scales=showScales;string caption,unit;Split(Caption.Text,out caption,out unit);if(unit.Length==0)unit=I18n.T(explicitUnit??"");Unit.Text=unit;Control number=(Control)Controls.OfType<SafeNumber>().FirstOrDefault()??Controls.OfType<TextBox>().FirstOrDefault();if(number==null)return;
   int unitWidth=string.IsNullOrEmpty(unit)?0:TextRenderer.MeasureText(unit,Unit.Font).Width+4;
   int valueWidth=Math.Min(108,Math.Max(88,width/3)),labelWidth=Math.Max(60,width-valueWidth-unitWidth-16);
   int rowHeight=Math.Max(44,TextRenderer.MeasureText(caption,Caption.Font,new Size(labelWidth,1000),TextFormatFlags.WordBreak).Height+12);
   Caption.SetBounds(0,0,labelWidth,rowHeight);number.SetBounds(labelWidth+8,(rowHeight-number.Height)/2,valueWidth,number.Height);Unit.SetBounds(number.Right+4,0,unitWidth,rowHeight);
   var slider=Controls.OfType<TrackBar>().FirstOrDefault();if(slider!=null){slider.Visible=showScales;slider.SetBounds(0,rowHeight,width,24);if(showScales)rowHeight+=28;}
   if(Issue.Text.Length>0){int issueHeight=TextRenderer.MeasureText(Issue.Text,Issue.Font,new Size(Math.Max(60,width-8),2000),TextFormatFlags.WordBreak).Height+8;Issue.SetBounds(4,rowHeight,width-8,issueHeight);rowHeight+=issueHeight;}
   Height=rowHeight;
  }finally{arranging=false;}}
 }
}
