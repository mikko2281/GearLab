using System;using System.IO;using System.Text;using System.Linq;using System.Drawing;using System.Globalization;using System.Collections.Generic;using System.Windows.Forms;using System.Web.Script.Serialization;



namespace GearLab {

 public class SafeNumber:NumericUpDown {

  public SafeNumber(){BorderStyle=BorderStyle.None;HandleCreated+=(s,e)=>NumberChrome.Attach(this);}
  public bool Committing;public Action<int> ScrollRequested;

  public bool TryRead(out decimal number){

   string text=Text.Trim().Replace(',','.');

   return decimal.TryParse(text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number)&&number>=Minimum&&number<=Maximum&&decimal.Round(number,DecimalPlaces)==number;

  }

  public void Commit(decimal number){Committing=true;try{UserEdit=false;Value=number;UpdateEditText();}finally{Committing=false;}}

  protected override void ValidateEditText(){decimal number;if(TryRead(out number))Commit(number);}

  protected override void OnMouseWheel(MouseEventArgs e){if(ScrollRequested!=null)ScrollRequested(e.Delta);}

 }

 public class SafeSlider:EditorTrackBar {

  public Action<int> ScrollRequested;protected override void OnMouseWheel(MouseEventArgs e){if(ScrollRequested!=null)ScrollRequested(e.Delta);}

 }

 public partial class MainForm:Form {
  internal event Action<int> HostedKindChanged;

  internal void ConfigureHostedKind(){AddRobotButton();kind.Visible=false;foreach(Control c in controls.Controls)if(c is Label&&I18n.Raw(c)=="Тип передачи")c.Visible=false;}

  internal void SetHostedKind(int index){if(index>=0&&index<TransmissionCatalog.All.Length&&kind.SelectedIndex!=index)kind.SelectedIndex=index;}



  internal InspectorWorkspace inspectorWorkspace;
  Parameters p=Engine.Starter(0);Result result;string modelKey,fitKey;CadAssembly cachedModel;bool lastFitFailed;

  static string GeometryKey(Parameters value){var copy=Engine.Clone(value);if(copy.Kind!=8||copy.FixedMember!=3)copy.InputRpm=30;copy.AxialForce=0;copy.ThrustMu=0;copy.InputTorque=.35;copy.Efficiency=.7;copy.LoadTorque=5;copy.AllowableBendingMPa=0;copy.ServiceFactor=1.5;copy.ExportScope=0;copy.AutoFit=false;return ReleaseSupport.Serialize(copy);}bool updating,dirty;FlowLayoutPanel controls;readonly Dictionary<int,Parameters> layoutState=new Dictionary<int,Parameters>();readonly Dictionary<int,Parameters> kindState=new Dictionary<int,Parameters>();System.Diagnostics.Stopwatch playback=System.Diagnostics.Stopwatch.StartNew();double lastTick;

  readonly Dictionary<string,SafeNumber> numbers=new Dictionary<string,SafeNumber>();

  readonly Dictionary<string,Panel> boxes=new Dictionary<string,Panel>();

  readonly Dictionary<string,SafeSlider> sliders=new Dictionary<string,SafeSlider>();

  readonly string[] kinds=TransmissionCatalog.Names;

  CheckBox reverse730;ComboBox cycloidStages;Label cycloidStagesLabel;Button resizeButton,bearingsButton;
  ComboBox kind,scheme,cycleLayout,preset,view,bearingPreset,stageMode,stageView,exportScope;CheckBox modelSettings,hideHousing;Label stageLabel;readonly IUserDialogs dialogs;string savedState,currentFile;bool closingApproved;Label schemeLabel,cycleLayoutLabel,title,banner,footer;CheckBox auto,dual,bearings,motor,integratedRing;Canvas canvas;DataGridView metrics,bom;TextBox notes;

  Button calculate,autoButton,run,fit,csv,dxf,step,print,reset3d;ToolStripMenuItem stepMenu;ToolStripMenuItem svgMenu,dxfMenu,saveMenu,saveAsMenu,openMenu,resetMenu,csvMenu,helpMenu,aboutMenu;TabControl tabs;readonly Dictionary<int,Button> ratioButtons=new Dictionary<int,Button>();Timer animation;ToolTip tips=new ToolTip();

  internal Parameters CurrentParameters {get{return p;}} internal bool SceneReady {get{return canvas.Viewer.Scene.Ready;}}
  public MainForm():this(new UserDialogs()){}

  public void ConfigureForRobot(Parameters seed,Func<Parameters,bool> accept){robotContext=true;seed=Engine.Clone(seed);seed.UseUniversalBase=false;Apply(seed,seed.AutoFit);ShowFullModel();var button=new Button{Text="Использовать редуктор в роботе",Width=285,Height=40,BackColor=Color.FromArgb(41,126,91),ForeColor=Color.White};button.Click+=(s,e)=>{if(!ReadControls())return;Recalculate();if(!result.Valid||!result.Model.Valid){dialogs.Info(this,"Исправьте геометрию перед применением.","Робот");return;}if(accept(Engine.Clone(p))){closingApproved=true;Close();}};controls.Controls.Add(button);controls.Controls.SetChildIndex(button,0);}

  public MainForm(IUserDialogs userDialogs){dialogs=userDialogs;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);

   Text="Gear Lab 7.7.0 · Калькулятор редукторов";Font=new Font("Segoe UI",9);Size=new Size(1460,980);MinimumSize=new Size(980,650);ScreenFit.Apply(this);AutoScaleDimensions=new SizeF(96,96);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;BackColor=Color.White;

   var menu=new MenuStrip{BackColor=Color.FromArgb(239,244,249)};var project=new ToolStripMenuItem("Проект");saveMenu=new ToolStripMenuItem("Сохранить…",null,(a,b)=>SaveProject()){ShortcutKeys=Keys.Control|Keys.S};saveAsMenu=new ToolStripMenuItem("Сохранить как…",null,(a,b)=>SaveProject(true)){ShortcutKeys=Keys.Control|Keys.Shift|Keys.S};openMenu=new ToolStripMenuItem("Открыть…",null,(a,b)=>OpenProject()){ShortcutKeys=Keys.Control|Keys.O};resetMenu=new ToolStripMenuItem("Сбросить текущий тип",null,(a,b)=>{if(ConfirmChanges())Apply(Engine.Starter(p.Kind),true);});project.DropDownItems.AddRange(new ToolStripItem[]{saveMenu,saveAsMenu,openMenu,resetMenu});

   var export=new ToolStripMenuItem("Экспорт");csvMenu=new ToolStripMenuItem("Список деталей CSV…",null,(a,b)=>Export("csv"));svgMenu=new ToolStripMenuItem("Эскиз SVG…",null,(a,b)=>Export("svg"));dxfMenu=new ToolStripMenuItem("Эскиз DXF…",null,(a,b)=>Export("dxf"));stepMenu=new ToolStripMenuItem("Полная 3D сборка STEP…",null,(a,b)=>Export("step"));export.DropDownItems.AddRange(new ToolStripItem[]{stepMenu,new ToolStripMenuItem("Детали для 3D-печати…",null,(a,b)=>ExportPrint()),csvMenu,svgMenu,dxfMenu});

   helpMenu=new ToolStripMenuItem("Как пользоваться",null,(a,b)=>dialogs.Help(this)){ShortcutKeys=Keys.F1};aboutMenu=new ToolStripMenuItem("О программе",null,(a,b)=>dialogs.Info(this,"Gear Lab "+ReleaseSupport.Version+"\nГеометрия и кинематика механических передач.\nWindows 10/11, .NET Framework 4.8. Работа без интернета.\nПолная инструкция, примеры и отчёт проверок — в папке релиза.","О программе"));menu.Items.AddRange(new ToolStripItem[]{project,export,helpMenu,aboutMenu});MainMenuStrip=menu;


   menu.Items.Add(new ToolStripMenuItem("Конструктор ступеней",null,(a,b)=>WorkspaceHost.Navigate(this,"train")));
   menu.Items.Insert(2,new ToolStripMenuItem("Робототехника",null,(a,b)=>WorkspaceHost.Navigate(this,"robot")));menu.Items.Add(new ToolStripMenuItem("Настройки",null,(a,b)=>{using(var f=new SettingsForm(this))f.ShowLocalizedDialog(this);}));

   var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.RowStyles.Add(new RowStyle(SizeType.Absolute,34));

   controls=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(12,10,8,10),BackColor=Color.FromArgb(241,245,249)};


   var robotButton=new Button{Text="＋ Робот: скелет → корпус",Width=285,Height=40,BackColor=Color.FromArgb(39,128,98),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};robotButton.Click+=(s,e)=>WorkspaceHost.Navigate(this,"robot");robotButton.Dispose();

   controls.Controls.Add(new Label{Text="ПАРАМЕТРЫ ПЕРЕДАЧИ",Width=290,Height=30,Font=new Font("Segoe UI",11,FontStyle.Bold),ForeColor=Color.FromArgb(34,70,102)});

   kind=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Тип передачи"};kind.Items.AddRange(kinds);kind.SelectedIndex=0;kind.SelectedIndexChanged+=(s,e)=>{if(updating)return;int selected=kind.SelectedIndex,old=p.Kind;if(!ReadControls()){updating=true;kind.SelectedIndex=old;updating=false;return;}kindState[old]=Engine.Clone(p);Parameters next;if(kindState.ContainsKey(selected))next=Engine.Clone(kindState[selected]);else{next=Engine.Starter(selected);if((p.MotorPreset>0&&p.MotorPreset<5)||p.MotorPreset==6||p.MotorPreset==7)Engine.SetPreset(next,p.MotorPreset);}if((p.MotorPreset==6||p.MotorPreset==7)&&selected!=0&&next.MotorPreset!=p.MotorPreset){Engine.SetPreset(next,p.MotorPreset);next.AutoFit=true;}Apply(next,next.AutoFit);};controls.Controls.Add(kind);

   controls.Controls.Add(new Label{Text="Мотор",Width=280,Height=23,Margin=new Padding(0,7,0,0),Font=new Font("Segoe UI",9)});

   MotorControls750();

   controls.Controls.Add(new Label{Text="Состав экспорта STEP / SVG / DXF / CSV",Width=280,Height=23});exportScope=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Состав экспорта"};exportScope.Items.AddRange(new[]{"Все детали сборки","Только рабочие профили","Только детали для печати"});exportScope.SelectedIndex=0;exportScope.SelectedIndexChanged+=(a,b)=>{if(updating)return;int index=exportScope.SelectedIndex;if(!ReadControls()){updating=true;exportScope.SelectedIndex=p.ExportScope;updating=false;return;}p.ExportScope=index;Recalculate();};controls.Controls.Add(exportScope);

   schemeLabel=new Label{Text="Что вращается на выходе",Width=280,Height=23,Margin=new Padding(0,8,0,0),Font=new Font("Segoe UI",9)};controls.Controls.Add(schemeLabel);

   scheme=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Выход циклоидального редуктора"};scheme.Items.AddRange(new[]{"Центральный фланец","Наружное кольцо (корпус)"});scheme.SelectedIndex=1;scheme.SelectedIndexChanged+=(s,e)=>{if(updating)return;bool selected=scheme.SelectedIndex==1;bool microOutput=Lid770.Available(p);if(!ReadControls()){updating=true;scheme.SelectedIndex=Lid770.Index(p);updating=false;return;}if(microOutput)p.LidOutput=!selected;else p.RingOutput=selected;canvas.Phase=0;Recalculate();};controls.Controls.Add(scheme);

   cycleLayoutLabel=new Label{Text="Компоновка циклоидального",Width=280,Height=23};controls.Controls.Add(cycleLayoutLabel);cycleLayout=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Компоновка циклоидального"};cycleLayout.Items.AddRange(new[]{"Обычная компоновка","Micro · адаптер NEMA"});cycleLayout.SelectedIndex=0;cycleLayout.SelectedIndexChanged+=(a,b)=>{if(updating)return;int target=cycleLayout.SelectedIndex;if(!ReadControls()){updating=true;cycleLayout.SelectedIndex=p.CycloidLayout;updating=false;return;}layoutState[p.Kind*10+p.CycloidLayout]=Engine.Clone(p);Parameters next=layoutState.ContainsKey(p.Kind*10+target)?Engine.Clone(layoutState[p.Kind*10+target]):target==1?(p.Kind==4?MicroPtkPreset.Starter():p.Kind==3?MicroPlanetPreset.Starter():MicroPreset.Starter()):Engine.Starter(p.Kind);if(target==1&&Drive710.Is23(p)){Engine.SetPreset(next,6);next.Ratio=p.Ratio;next.AutoFit=true;}Apply(next,next.AutoFit);if(target==1&&canvas.View<5)ShowFullModel();};controls.Controls.Add(cycleLayout);

   AddNumber("Ratio","Передаточное число i",1,200,2,1,true);

   var presets=new FlowLayoutPanel{Width=280,Height=34,WrapContents=false,Margin=new Padding(0,4,0,4)};foreach(int ratio in new[]{8,9,20,30,60}){int x=ratio;var b=new Button{Text=ratio+":1",Width=50,Height=28,Margin=new Padding(2),FlatStyle=FlatStyle.Flat};b.Click+=(s,e)=>{if(Modular730.Is(p)){stageMode.SelectedIndex=x==8?1:x==9?2:3;return;}updating=true;if(MicroPlanetPreset.Is(p)&&stageMode!=null)stageMode.SelectedIndex=0;numbers["Ratio"].Commit(MultiCycloid.Is(p)?MultiCycloid.Quick(x,p.CycloidStages):MicroPtkPreset.Is(p)?MicroPtkPreset.Quick(x):p.Kind==4?WaveQuickRatio(x):MicroPlanetPreset.Is(p)?MicroPlanetPreset.Quick(x):x);if(p.Kind==4&&!MicroPtkPreset.Is(p)){var q=Engine.Clone(p);q.Ratio=WaveQuickRatio(x);numbers["Radius"].Commit((decimal)Math.Ceiling(Math.Max(p.Radius,WaveFastModel.MinimumRadius(q)+.05)*100)/100);}updating=false;CommitAndCalculate();};ratioButtons[x]=b;presets.Controls.Add(b);}controls.Controls.Add(presets);

   stageLabel=new Label{Text="Планетарные ступени",Width=280,Height=23};controls.Controls.Add(stageLabel);stageMode=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Число планетарных ступеней"};stageMode.Items.AddRange(new[]{"Авто 1–3 ступени","Одна ступень","Две ступени","Три ступени"});stageMode.SelectedIndex=0;stageMode.SelectedIndexChanged+=(a,b)=>{if(updating)return;int choice=stageMode.SelectedIndex;if(!ReadControls()){updating=true;stageMode.SelectedIndex=p.PlanetStages;updating=false;return;}if(Modular730.Is(p)){p.PlanetStages=Math.Max(1,choice);p.Ratio=Math.Pow(4,p.PlanetStages);Apply(p,p.AutoFit);return;}p.PlanetStages=choice;canvas.Phase=0;Recalculate();};controls.Controls.Add(stageMode);
   reverse730=new CheckBox{Text="Ускоритель · привод от водила",Width=280,Height=30,Visible=false};
   reverse730.CheckedChanged+=(a,b)=>{if(updating||!Modular730.Is(p))return;p.CarrierDriveDemo=reverse730.Checked;canvas.Phase=0;RefreshFields();Recalculate();};controls.Controls.Add(reverse730);cycloidStagesLabel=new Label{Text="Ступени циклоидального",Width=280,Height=23};controls.Controls.Add(cycloidStagesLabel);cycloidStages=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Число циклоидальных ступеней"};cycloidStages.Items.AddRange(new[]{"Одна ступень (до 120:1)","Две ступени (25…3600:1)","Три ступени (125…216000:1)"});cycloidStages.SelectedIndex=0;cycloidStages.SelectedIndexChanged+=(a,b)=>{if(updating||!cycloidStages.Visible)return;int n=cycloidStages.SelectedIndex+1;if(n==p.CycloidStages)return;if(!ReadControls()){updating=true;cycloidStages.SelectedIndex=p.CycloidStages-1;updating=false;return;}SetCycloidStages(n);};controls.Controls.Add(cycloidStages);

      AddNumber("RatioTolerance","Допуск суммарного отношения, %",0,10,2,.1m,false);

   AddNumber("Overall","Габарит рабочего узла, мм",0,2000,2,1,true);

   auto=new CheckBox{Text="Подбирать размеры автоматически",Checked=true,Width=290,Height=32};auto.CheckedChanged+=(s,e)=>{if(updating)return;if(ReadControls()){p.AutoFit=auto.Checked;RefreshFields();Recalculate();}else{updating=true;auto.Checked=p.AutoFit;updating=false;}};tips.SetLocalizedToolTip(auto,"Под заданный габарит: циклоидальный — R/e/пальцы; зубчатый/планетарный — модуль; ремень — межосевое. 0 мм отключает ограничение.");controls.Controls.Add(auto);

   dual=new CheckBox{Text="Два диска на одном валу (180°)",Width=290,Height=30,Checked=true};dual.CheckedChanged+=(s,e)=>{if(updating)return;bool value=dual.Checked;if(!ReadControls()){updating=true;dual.Checked=p.Discs==2;updating=false;return;}p.Discs=value?2:1;Recalculate();};controls.Controls.Add(dual);

   integratedRing=new CheckBox{Text="Зацепы кольца — часть корпуса",Width=290,Height=30};integratedRing.CheckedChanged+=(s,e)=>{if(updating)return;bool value=integratedRing.Checked;if(!ReadControls()){updating=true;integratedRing.Checked=p.IntegratedRing;updating=false;return;}p.IntegratedRing=value;canvas.Phase=0;Recalculate();};tips.SetLocalizedToolTip(integratedRing,"Циклоидальный: вместо отдельных роликов и осей — зацепы, соединённые со стенкой. Контакт со скольжением. Планетарное кольцо уже объединено с корпусом.");controls.Controls.Add(integratedRing);

   AddNumber("RingTeethStyle","Печатные зацепы: 0 — сплошные, 1 — на перемычках",0,1,0,1,false);AddNumber("RingBridge","Связка зацепа с корпусом (0=авто), мм",0,40,2,.1m,false);

   bearings=new CheckBox{Text="Задать подшипник диска",Width=290,Height=30,Checked=true};bearings.CheckedChanged+=(s,e)=>{if(updating)return;bool value=bearings.Checked;if(!ReadControls()){updating=true;bearings.Checked=p.BearingSimulation;updating=false;return;}p.BearingSimulation=value;if(!value&&canvas.View==4){canvas.View=0;}Recalculate();};controls.Controls.Add(bearings);

   AddNumber("Radius","Радиус центров зацепления R, мм",5,1000,2,.5m,true);AddNumber("Roller","Диаметр ролика / зацепа, мм",.5m,50,2,.1m,true);AddNumber("Eccentric","Эксцентриситет e, мм",.01m,20,2,.05m,true);

   AddNumber("Clearance","Радиальный зазор c, мм",0,2,3,.01m,false);AddNumber("Bore","Подшипник: наружный Ø D, мм",1,150,2,.5m,false);AddNumber("Shaft","Входной вал Ø, мм",1,100,2,.5m,false);

   AddNumber("MicroFrontExtension","Micro: выступ шейки сверху, мм",0,20,2,.1m,false);AddNumber("MicroJournal","Micro: шейка входных опор Ø, мм",1,30,2,.1m,false);AddNumber("MicroHeight","Micro: высота корпуса, мм (0 — по толщине дисков)",0,150,1,1m,false);AddNumber("MicroCaseBolt","Micro: болты разъёмного корпуса M (2 / 2,5 / 3 / 4)",2,4,1,.5m,false);AddNumber("HelixAngle","Косой зуб: угол наклона β, ° (0 — прямой)",0,35,1,1m,false);AddNumber("ShaftFlat","Вал мотора: лыска от оси, мм (0 — круглый)",0,20,3,.05m,false);AddNumber("ShaftClearance","Вал мотора: зазор печати на сторону, мм",0,1,2,.05m,false);AddNumber("MicroRollerLength","Micro: длина центральных втулок, мм",1,50,2,.5m,false);AddNumber("MicroAdapterHeight","Micro: высота моторного адаптера, мм",0,30,2,.5m,false);

   AddNumber("OutputPins","Пальцев центрального фланца, шт.",3,16,0,1,false);AddNumber("OutputPin","Диаметр пальца фланца, мм",1,30,2,.5m,false);AddNumber("OutputRadius","Радиус пальцев фланца, мм",1,500,2,.5m,false);AddNumber("Discs","Количество дисков",1,2,0,1,false);

   AddNumber("Thickness","Толщина одного диска, мм",1,100,2,.5m,false);AddNumber("Web","Минимальная перемычка, мм",.1m,20,2,.1m,false);AddNumber("Segments","Сегментов профиля, минимум",360,20000,0,120,false);

   AddNumber("Teeth","Зубьев ведущего колеса / солнца",8,200,0,1,false);AddNumber("Module","Модуль m, мм",.1m,10,4,.01m,false);AddNumber("Pitch","Шаг зубчатого ремня, мм",.5m,20,2,.5m,false);AddNumber("Center","Межосевое расстояние, мм",5,2000,2,1,false);AddNumber("Planets","Число сателлитов",2,8,0,1,false);

   AddNumber("Wall","Условная стенка / крышка, мм",0,30,2,.5m,false);AddNumber("OutputShaft","Выходной вал Ø, мм",1,100,2,.5m,false);AddNumber("DiscGap","Зазор между дисками, мм",0,20,2,.1m,false);AddNumber("PlanetPin","Ось сателлита Ø, мм",.5m,50,2,.5m,false);AddNumber("IntermediateShaft","Промежуточный вал Ø, мм",1,100,2,.5m,false);AddNumber("PlanetBacklash","Боковой зазор пары, мм",0,.6m,2,.01m,false);AddNumber("StageGap","Межступенчатый зазор, мм",0,50,2,.5m,false);AddNumber("InputRpm","Вход для анимации, об/мин",.1m,3000,2,5,false);

   bearingPreset=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Размерный шаблон подшипника"};bearingPreset.Items.Add("Подшипник диска · свой размер");foreach(var option in BearingCatalog.All)bearingPreset.Items.Add(option.Title);bearingPreset.DropDownWidth=420;bearingPreset.MaxDropDownItems=12;bearingPreset.SelectedIndexChanged+=(s,e)=>ChangeBearing760();controls.Controls.Add(bearingPreset);

   AddNumber("WaveWall","Стенка гибкого колеса, мм",.3m,3,2,.1m,false);AddNumber("WaveBearingWall","Стенка гибкого подшипника, мм",.5m,4,2,.1m,false);AddNumber("InputTorque","Входной момент, Н·м",0,1000,3,.05m,false);AddNumber("SeatAllowance","Прибавка к Ø гнезда, мм",0,.4m,2,.01m,false);AddNumber("AxialForce","Осевая сила, Н",0,50000,2,1,false);AddNumber("ThrustMu","Трение опоры μ",0,1,4,.0005m,false);AddNumber("Efficiency","КПД",.01m,1,3,.01m,false);AddNumber("LoadTorque","Нагрузка выхода, Н·м",0,100000,3,.1m,false);
   AddNumber("BearingInner","Подшипник: внутренний Ø d, мм",1,100,2,.5m,false);AddNumber("BearingWidth","Подшипник: ширина B, мм",1,50,2,.5m,false);AddNumber("BallDiameter","Диаметр шарика, мм",.1m,20,2,.1m,false);AddNumber("BallCount","Шариков в опоре диска, шт.",3,30,0,1,false);

   AddNumber("MotorFrame","Торец мотора: сторона, мм",0,200,2,.5m,false);AddNumber("MotorMount","Шаг 4 отверстий мотора, мм",0,180,2,.5m,false);AddNumber("MotorPilot","Бурт мотора Ø, мм",0,150,2,.5m,false);AddNumber("MotorHole","Отверстие адаптера Ø, мм",0,20,2,.1m,false);AddNumber("MotorLength","Длина корпуса мотора, мм",0,300,2,.5m,false);

   modelSettings=new CheckBox{Text="Параметры корпуса и 3D-сборки",Width=290,Height=34};modelSettings.CheckedChanged+=(a,b)=>{if(updating)return;bool target=modelSettings.Checked;updating=true;modelSettings.Checked=true;updating=false;if(!ReadControls()){updating=true;modelSettings.Checked=!target;updating=false;return;}updating=true;modelSettings.Checked=target;updating=false;RefreshFields();};controls.Controls.Add(modelSettings);

   AddNumber("ModelCover","3D: минимум толщины крышек, мм",3,50,2,.5m,false);AddNumber("ModelFlange","3D: монтажный пояс снаружи, мм",2,40,2,.5m,false);AddNumber("ModelGap","3D: осевой зазор, мм",.05m,10,2,.05m,false);AddNumber("ModelBolt","Стяжные (средние) болты M, мм",1,10,2,.5m,false);AddNumber("ModelBoltCount","3D: болтов круглого корпуса, шт.",3,16,0,1,false);AddNumber("ModelShaftExtension","3D: выступ вала, мм",2,100,2,1,false);AddNumber("ModelInputBearingD","3D: входная опора D, мм",5,150,2,.5m,false);AddNumber("ModelInputBearingB","3D: входная опора B, мм",2,50,2,.5m,false);AddNumber("ModelCaseInner","3D: выходная опора d (0=авто), мм",0,500,2,.5m,false);AddNumber("ModelCaseOuter","3D: выходная опора D (0=авто), мм",0,700,2,.5m,false);AddNumber("ModelCaseBearingB","3D: выходная опора B, мм",2,100,2,.5m,false);AddNumber("ModelRollerAxle","3D: ось ролика Ø, мм",.5m,20,2,.1m,false);AddNumber("ModelBeltThickness","3D: толщина ленты ремня, мм",.2m,10,2,.1m,false);AddNumber("ModelBushWall","3D: стенка втулки сателлита, мм",.2m,10,2,.1m,false);

   AddTransmissionFields();
   var right=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Padding=new Padding(4,2,4,2)};right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,30));right.RowStyles.Add(new RowStyle(SizeType.Absolute,66));right.RowStyles.Add(new RowStyle(SizeType.AutoSize));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.AutoSize));

   title=new Label{Dock=DockStyle.Fill,Font=new Font("Segoe UI",11,FontStyle.Bold),ForeColor=Color.FromArgb(24,61,93),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};right.Controls.Add(title,0,0);

   banner=new Label{Dock=DockStyle.Fill,Padding=new Padding(6,3,6,3),Font=new Font("Segoe UI",9),AutoEllipsis=true};right.Controls.Add(banner,0,1);tips.SetLocalizedToolTip(banner,"Все подробности находятся на вкладке «Проверки».");

   var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,Padding=new Padding(0,5,0,5),WrapContents=true};

   calculate=UiAppearance.Primary(Button("Рассчитать",110,(s,e)=>CommitAndCalculate()));autoButton=Button("Подобрать размеры",160,(s,e)=>{if(!ReadControls())return;updating=true;auto.Checked=true;updating=false;RefreshFields();Recalculate();});

   run=Button("Запустить",104,(s,e)=>{if(dirty||result==null||!result.Valid)return;canvas.ShowMotion=!canvas.ShowMotion;run.Text=canvas.ShowMotion?"Пауза":"Запустить";});

   reset3d=Button("Сбросить 3D",120,(a,b)=>{if(!ReadControls())return;Engine.ResetCadSettings(p);RefreshFields();Recalculate(false);if(p.Kind==0)layoutState[p.CycloidLayout]=Engine.Clone(p);footer.Text="Настройки корпуса и опор восстановлены. Размеры рабочих профилей сохранены.";});tips.SetLocalizedToolTip(reset3d,"Восстанавливает параметры корпуса и опор для текущей схемы. Передаточное число и размеры шестерён остаются заданными.");

   fit=Button("Вписать",80,(s,e)=>{canvas.FitView();});csv=Button("CSV деталей",116,(s,e)=>Export("csv"));dxf=Button("DXF деталей",120,(s,e)=>Export("dxf"));step=Button("STEP сборка",130,(a,b)=>Export("step"));print=Button("Для печати…",126,(a,b)=>ExportPrint());

   view=new EditorComboBox{Width=235,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Вид механизма",Margin=new Padding(0,5,5,2)};view.SelectedIndexChanged+=(a,b)=>{if(updating||canvas==null||view.SelectedItem==null)return;canvas.View=((ViewOption)view.SelectedItem).Id;canvas.Zoom=1;run.Enabled=result!=null&&result.Valid&&(canvas.View<5||result.Model.Valid);canvas.Invalidate();};

   stageView=new EditorComboBox{Width=175,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Показанная ступень",Margin=new Padding(0,5,5,2)};stageView.SelectedIndexChanged+=(a,b)=>{if(updating||canvas==null)return;canvas.StageIndex=Math.Max(0,stageView.SelectedIndex);canvas.Invalidate();};

   motor=new CheckBox{Text="Крепление мотора",Checked=true,Width=170,Height=30};motor.CheckedChanged+=(s,e)=>{if(canvas!=null){canvas.ShowMotor=motor.Checked;canvas.Invalidate();}};

   hideHousing=new CheckBox{Text="Скрыть корпус в 3D",Width=175,Height=30};hideHousing.CheckedChanged+=(a,b)=>{if(updating)return;canvas.HideHousing=hideHousing.Checked;canvas.Invalidate();};resizeButton=Button("Изменить размеры",150,(a,b)=>ToggleResize());tips.SetLocalizedToolTip(resizeButton,"На чертеже сверху появится круг габарита с ручками: тяните — редуктор перестраивается под новый диаметр.");bearingsButton=Button("Подшипники…",120,(a,b)=>OpenBearings(null));tips.SetLocalizedToolTip(bearingsButton,"Где какой подшипник: выбор из каталога ГОСТ/ISO или свой размер; «Подобрать по ГОСТ» — покупные под текущий габарит.");toolbar.Controls.AddRange(new Control[]{calculate,autoButton,resizeButton,bearingsButton,Button("Эмуляция печати",154,(s,e)=>Simulate720()),view,stageView,motor,hideHousing,reset3d});right.Controls.Add(toolbar,0,2);AcceptButton=calculate;

   tabs=new EditorTabs{Dock=DockStyle.Fill};var drawing=new TabPage("Модель и чертёж");var detail=new TabPage("Детали и размеры");var check=new TabPage("Проверки и допущения");canvas=new Canvas{Dock=DockStyle.Fill};canvas.OverallChanging+=d=>ApplyOverall(d,false);canvas.OverallChanged+=d=>ApplyOverall(d,true);drawing.Controls.Add(canvas);canvas.VisibilityChanged+=()=>{bool old=updating;updating=true;hideHousing.Checked=canvas.HideHousing;updating=old;};

   var detailRows=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2};detailRows.RowStyles.Add(new RowStyle(SizeType.Percent,36));detailRows.RowStyles.Add(new RowStyle(SizeType.Percent,64));

   metrics=Grid();metrics.Columns.Add("name","Параметр");metrics.Columns.Add("value","Значение");bom=Grid();bom.Columns.Add("name","Деталь");bom.Columns.Add("size","Размер / описание");bom.Columns.Add("quantity","Кол-во");bom.Columns.Add("status","Основание");bom.Columns[0].FillWeight=24;bom.Columns[1].FillWeight=44;bom.Columns[2].FillWeight=9;bom.Columns[3].FillWeight=23;

   detailRows.Controls.Add(metrics,0,0);detailRows.Controls.Add(bom,0,1);detail.Controls.Add(detailRows);notes=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,BorderStyle=BorderStyle.None,BackColor=Color.White,Font=new Font("Segoe UI",10)};check.Padding=new Padding(14);check.Controls.Add(notes);

   tabs.TabPages.AddRange(new[]{drawing,detail,check});right.Controls.Add(tabs,0,3);var playbackBar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,Padding=new Padding(3,3,3,0),WrapContents=true};playbackBar.Controls.AddRange(new Control[]{run,fit,csv,dxf,step,print});playbackBar.Controls.Add(new PlaybackControl());right.Controls.Add(playbackBar,0,4);ScreenFit.WrapToWidth(toolbar,right);ScreenFit.WrapToWidth(playbackBar,right);footer=new Label{Dock=DockStyle.Fill,Padding=new Padding(12,4,8,0),Font=new Font("Segoe UI",9),Text="Список деталей предварительный. Маркировки подшипников, крепёж и прочность требуют CAD и расчёта."};

   updating=true;inspectorWorkspace=new InspectorWorkspace(this,right,controls);updating=false;body.Controls.Add(inspectorWorkspace,0,0);body.Controls.Add(footer,0,1);Controls.Add(body);Controls.Add(menu);

   animation=new Timer{Interval=33};animation.Tick+=(s,e)=>{double now=playback.Elapsed.TotalSeconds,dt=Math.Min(.15,now-lastTick);lastTick=now;if(canvas.ShowMotion&&!dirty&&result!=null&&result.Valid&&WindowState!=FormWindowState.Minimized&&tabs.SelectedIndex==0){canvas.Phase+=dt*Modular730.Rpm(p,result)*Engine.Tau/60*AppSettings.Current.AnimationScale;canvas.PresentFrame();}};animation.Start();FormClosed+=(s,e)=>{animation.Dispose();tips.Dispose();};

   InitializeWaveExport();InitializeTransmissionTools();InitializeParameterGroups();Apply(p,true);savedState=ReleaseSupport.Serialize(p);controls.VisibleChanged+=(a,b)=>{if(controls.Visible)RefreshParameterGroups();};

   Shown+=(a,b)=>{var area=Screen.FromControl(this).WorkingArea;if(Width>area.Width||Height>area.Height){Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));Location=area.Location;}};FormClosing+=(a,b)=>{if(printExportBusy||waveExportBusy){b.Cancel=true;return;}if(!closingApproved&&!ConfirmChanges())b.Cancel=true;};

  }

  static Button Button(string text,int width,EventHandler action){var b=new Button{Text=text,Width=width,Height=32,Margin=new Padding(0,2,5,2)};b.Click+=action;return b;}

  static DataGridView Grid(){return new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,DefaultCellStyle=new DataGridViewCellStyle{WrapMode=DataGridViewTriState.True,Padding=new Padding(5)},AlternatingRowsDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(241,246,250)}};}

  void ScrollSide(int delta){int y=-controls.AutoScrollPosition.Y;controls.AutoScrollPosition=new Point(0,Math.Max(0,y-delta));}

  bool VisibleField(string key){if(key=="SeatAllowance")return Drive710.Allowed(p)||Modular730.Is(p);if(key=="ThrustMu"||key=="AxialForce")return Drive710.Extra(p)>0;if(key=="PlanetBacklash")return Modular730.Is(p);
   if(Modular730.Is(p)&&new[]{"Ratio","Planets","Teeth","RatioTolerance","Shaft","OutputShaft","IntermediateShaft","MotorFrame","MotorHole","MotorPilot","MotorMount","MotorLength"}.Contains(key))return false;if(key=="AllowableBendingMPa"||key=="ServiceFactor")return ReducerFieldPolicy.Strength(p);if(key=="InputTorque")return true;if(key=="Efficiency")return p.Kind!=5&&p.Kind!=10;if(p.Kind>=5)return TransmissionField(key);if(new[]{"WormStarts","WormDiameterFactor","Friction","PressureAngle","ShaftAngle","AxisOffset","SpiralAngle","GloboidDepth","RvPins","CrankCount","PlanetTeeth","SecondPlanetTeeth","FixedMember","SecondInputRpm","InnerPolePairs","OuterPolePairs","MagnetThickness","AirGap","RackLength","RackTravel","RackPosition"}.Contains(key))return false;if(key.StartsWith("Wave"))return false;if(new[]{"InputTorque","Efficiency","LoadTorque"}.Contains(key))return p.Kind==4;if(MicroPtkPreset.Is(p))return new[]{"Ratio","Overall","BallDiameter","Eccentric","Radius","Thickness","Clearance","InputRpm","ShaftFlat","ShaftClearance"}.Contains(key);if(p.Kind==4&&key=="MotorHole")return false;if(p.Kind==4)return new[]{"Ratio","Overall","Shaft","OutputShaft","Radius","BallDiameter","Eccentric","Thickness","Wall","Clearance","InputRpm","MotorFrame","MotorMount","MotorPilot","MotorHole","MotorLength"}.Contains(key);if(key.StartsWith("Micro")||key=="ShaftFlat"||key=="ShaftClearance")return (p.Kind==0||p.Kind==3)&&p.CycloidLayout==1;if(key=="ModelBolt"&&(p.Kind==0||p.Kind==3)&&p.CycloidLayout==1)return true;if(key=="HelixAngle")return p.Kind==3&&p.CycloidLayout==1;if(key=="RingTeethStyle")return p.Kind==0&&p.IntegratedRing;if(key=="RingBridge")return p.Kind==0&&p.IntegratedRing&&p.RingTeethStyle==1;if(key.StartsWith("Model"))return modelSettings!=null&&modelSettings.Checked&&ReducerFieldPolicy.ModelField(p,key);return new[]{"Ratio","Overall","Shaft","Thickness","Wall","InputRpm","MotorFrame","MotorMount","MotorPilot","MotorHole","MotorLength"}.Contains(key)||(p.Kind==0&&new[]{"Radius","Roller","Eccentric","Clearance","Bore","OutputPins","OutputPin","OutputRadius","Web","Segments"}.Contains(key))||(p.Kind==0&&p.Discs==2&&key=="DiscGap")||(p.Kind==0&&p.BearingSimulation&&new[]{"Bore","BearingInner","BearingWidth","BallDiameter","BallCount"}.Contains(key))||(p.Kind>0&&(key=="Teeth"||key=="OutputShaft"))||((p.Kind==1||p.Kind==3||p.Kind==4)&&key=="Module")||(p.Kind==2&&(key=="Pitch"||key=="Center"))||(p.Kind==3&&new[]{"Planets","PlanetPin","RatioTolerance","StageGap","IntermediateShaft"}.Contains(key));}

  void AddNumber(string key,string titleText,decimal min,decimal max,int digits,decimal step,bool slider){

   var panel=new ReducerParameterRow(titleText);

   var n=new SafeNumber{Minimum=min,Maximum=max,DecimalPlaces=digits,Increment=step,Width=112,Location=new Point(168,25),TextAlign=HorizontalAlignment.Right,AccessibleName=titleText};n.ScrollRequested=ScrollSide;numbers[key]=n;boxes[key]=panel;panel.Controls.Add(n);tips.SetLocalizedToolTip(n,"От "+min+" до "+max+". Точность: "+digits+" знаков. Точка и запятая допустимы.");

   n.TextChanged+=(s,e)=>{if(!updating&&!n.Committing){MarkDirty();ShowInputIssue(key);}};n.ValueChanged+=(s,e)=>{if(updating||n.Committing)return;updating=true;n.Commit(n.Value);updating=false;CommitAndCalculate();};n.Leave+=(s,e)=>{if(!updating&&dirty)CommitAndCalculate();};

   if(slider){int scale=digits==0?1:100;var t=new SafeSlider{Minimum=(int)(min*scale),Maximum=(int)(max*scale),SmallChange=Math.Max(1,(int)(step*scale)),LargeChange=Math.Max(1,(int)(step*scale*5)),TickStyle=TickStyle.None,TabStop=false,Width=286,Height=27,Location=new Point(0,54)};t.ScrollRequested=ScrollSide;t.ValueChanged+=(s,e)=>{if(updating)return;updating=true;n.Commit((decimal)t.Value/scale);updating=false;CommitAndCalculate();};sliders[key]=t;panel.Controls.Add(t);}

   controls.Controls.Add(panel);

  }

  void MarkDirty(){foreach(var row in boxes.Values.OfType<ReducerParameterRow>())if(row.GeometryIssue)row.SetIssue("");dirty=true;UpdateCaption();if(canvas!=null){canvas.ShowMotion=false;canvas.Invalidate();}if(banner!=null){banner.BackColor=Color.FromArgb(255,247,221);banner.ForeColor=Color.FromArgb(118,86,12);banner.Text="Ввод ещё не применён. Нажмите «Рассчитать» / Enter или перейдите в другое поле.\nПока показан предыдущий расчёт; экспорт профиля временно выключен.";}if(dxf!=null){dxf.Enabled=false;svgMenu.Enabled=false;dxfMenu.Enabled=false;run.Enabled=false;run.Text="Запустить";if(reset3d!=null)reset3d.Enabled=false;if(step!=null){step.Enabled=false;stepMenu.Enabled=false;print.Enabled=false;}fit.Enabled=false;view.Enabled=false;stageView.Enabled=false;}}

  bool ReadControls(){

   var next=Engine.Clone(p);var values=new Dictionary<string,decimal>();var invalid=new List<string>();

   foreach(var kv in numbers){if(!VisibleField(kv.Key))continue;ShowInputIssue(kv.Key);decimal number;if(!kv.Value.TryRead(out number)){kv.Value.BackColor=Color.MistyRose;invalid.Add(kv.Value.AccessibleName+": число от "+kv.Value.Minimum+" до "+kv.Value.Maximum+", не более "+kv.Value.DecimalPlaces+" знаков после запятой.");}else{values[kv.Key]=number;var prop=typeof(Parameters).GetProperty(kv.Key);prop.SetValue(next,prop.PropertyType==typeof(int)?(object)(int)number:(double)number,null);}}

   if(invalid.Count>0){MarkDirty();banner.BackColor=Color.MistyRose;banner.ForeColor=Color.Maroon;banner.Text="Некорректный ввод\n"+string.Join("\n",invalid.Take(3));notes.Text=string.Join("\r\n\r\n",invalid);return false;}

   if(next.Kind==0&&next.BearingSimulation&&auto.Checked&&(Math.Abs(p.BearingInner-next.BearingInner)>.001||Math.Abs(p.Bore-next.Bore)>.001||Math.Abs(p.BearingWidth-next.BearingWidth)>.001)){
    string issue=Fit760.Resolve(next,p);
    if(issue!=null&&issue.StartsWith("С этими")){RefreshFields();footer.Text=issue;dialogs.Info(this,issue,"Размер подшипника отклонён");return false;}
   }
   updating=true;foreach(var kv in values)numbers[kv.Key].Commit(kv.Value);updating=false;p=next;p.AutoFit=auto.Checked;dirty=false;return true;

  }

  void CommitAndCalculate(){if(updating||canvas==null)return;if(ReadControls())Recalculate();}

  void RefreshFields(){

   bool old=updating;updating=true;int scroll=-controls.AutoScrollPosition.Y;var radiusLabel=numbers["Radius"].Parent.Controls.OfType<Label>().FirstOrDefault();if(radiusLabel!=null)radiusLabel.Text=p.Kind==4?"Радиус впадин жёсткого кольца, мм":"Радиус центров зацепления R, мм";if(HostedKindChanged!=null)HostedKindChanged(p.Kind);controls.SuspendLayout();kind.SelectedIndex=p.Kind;universalBase.Checked=p.UseUniversalBase;scheme.Items[0]=Lid770.Available(p)?"Верхняя крышка (корпус закреплён)":"Центральный фланец";scheme.SelectedIndex=Lid770.Index(p);scheme.Visible=schemeLabel.Visible=p.Kind==0||Lid770.Available(p);scheme.Enabled=p.CycloidLayout==0||Lid770.Available(p);cycleLayout.Visible=cycleLayoutLabel.Visible=p.Kind==0||p.Kind==3||p.Kind==4;cycleLayoutLabel.Text=p.Kind==3?"Компоновка планетарного":"Компоновка циклоидального";cycleLayout.SelectedIndex=p.CycloidLayout;dual.Enabled=p.CycloidLayout==0;auto.Visible=true;exportScope.SelectedIndex=p.ExportScope;SyncMotor750();dual.Visible=p.Kind==0||p.Kind==7;dual.Checked=p.Discs==2;integratedRing.Visible=p.Kind==0;integratedRing.Checked=p.IntegratedRing;bearings.Checked=p.BearingSimulation;bearings.Visible=p.Kind==0;bearingPreset.Visible=p.Kind==0&&p.BearingSimulation;modelSettings.Visible=p.Kind!=4;bearingPreset.SelectedIndex=BearingCatalog.All.IndexOf(BearingCatalog.Find(p.BearingInner,p.Bore,p.BearingWidth))+1;reverse730.Visible=Modular730.Is(p);reverse730.Checked=p.CarrierDriveDemo;stageMode.Visible=p.Kind==3;stageLabel.Visible=p.Kind==3;stageMode.SelectedIndex=p.PlanetStages;cycloidStages.Visible=cycloidStagesLabel.Visible=p.Kind==0&&p.CycloidLayout==0;cycloidStages.SelectedIndex=Math.Max(0,Math.Min(2,p.CycloidStages-1));

   foreach(var quick in ratioButtons){quick.Value.Visible=!Modular730.Is(p)||quick.Key<=20;
    if(Modular730.Is(p)){int factor=quick.Key==8?4:quick.Key==9?16:64;quick.Value.Text=p.CarrierDriveDemo?"×"+factor:factor+":1";continue;}
    quick.Value.Text=(MultiCycloid.Is(p)?MultiCycloid.Quick(quick.Key,p.CycloidStages):MicroPtkPreset.Is(p)?MicroPtkPreset.Quick(quick.Key):p.Kind==4?WaveQuickRatio(quick.Key):MicroPlanetPreset.Is(p)?MicroPlanetPreset.Quick(quick.Key):quick.Key)+":1";}RefreshViews();

   foreach(var kv in numbers){string key=kv.Key;var n=kv.Value;double value=Convert.ToDouble(typeof(Parameters).GetProperty(key).GetValue(p,null));if(key=="InputRpm"){n.Minimum=p.Kind>=5?-100000:.1m;n.Maximum=p.Kind>=5?100000:3000;}if(key=="Ratio")n.Maximum=MultiCycloid.Is(p)?(decimal)MultiCycloid.Max(p.CycloidStages):Math.Max(200m,(decimal)Math.Ceiling(value));if(value<(double)n.Minimum||value>(double)n.Maximum)throw new InvalidOperationException("Размер "+key+" вне допустимого диапазона.");n.Commit((decimal)value);boxes[key].Visible=VisibleField(key);bool enabled=!ReducerFieldPolicy.Derived(p,key);if(p.CycloidLayout==1&&(key=="ModelFlange"||key=="ModelBoltCount"))enabled=false;n.Enabled=enabled;if(sliders.ContainsKey(key)){var t=sliders[key];t.Enabled=enabled;t.Value=(int)((decimal)value*(n.DecimalPlaces==0?1:100));}}

   RefreshParameterGroups();controls.ResumeLayout();controls.AutoScrollPosition=new Point(0,scroll);updating=old;

  }

  void Apply(Parameters value,bool autoMode){if(robotContext)value.UseUniversalBase=false;int keepView=canvas.View>=5?canvas.View:0;updating=true;p=Engine.Clone(value);p.AutoFit=autoMode;auto.Checked=autoMode;dirty=false;updating=false;canvas.Phase=0;canvas.StageIndex=0;canvas.View=0;canvas.ShowMotion=false;run.Text="Запустить";RefreshFields();Recalculate();if(keepView>=5)ShowModelView(keepView);}

  void Recalculate(bool fitWorking=true){

   if(updating)return;p.AutoFit=auto.Checked;bool autoFailed=false;string beforeFit=GeometryKey(p);if(auto.Checked&&fitWorking){if(fitKey!=beforeFit){lastFitFailed=!Engine.FitOverall(p);fitKey=GeometryKey(p);}autoFailed=lastFitFailed;}else if(!auto.Checked)fitKey=null;result=Engine.Calculate(p);if(!fitWorking&&auto.Checked&&result.Valid){fitKey=GeometryKey(p);lastFitFailed=false;}string key=GeometryKey(p);if(key!=modelKey||cachedModel==null){cachedModel=CadBuilder.Build(result);modelKey=key;}result.Model=cachedModel;if(p.Kind>=5&&result.Valid&&cachedModel.Valid&&result.TransmissionMotions.Count==0)TransmissionGeometry.BindCached(result,cachedModel);if(autoFailed)result.Error("Автоподбор не нашёл допустимую геометрию. Увеличьте общий габарит или измените отношение, вал, подшипник и размеры деталей."+(MicroSize.Is(p)?" Подшипники при изменении размера не меняются — кнопка «Подшипники…» → «Подобрать по ГОСТ».":""),"Overall");

   RefreshFields();dirty=false;canvas.Owner=p;canvas.Result=result;if(!result.Valid){canvas.ShowMotion=false;run.Text="Запустить";}canvas.Invalidate();

   title.Text=kinds[p.Kind]+((p.Kind==0||p.Kind==3||p.Kind==4)&&p.CycloidLayout==1?" Micro":"")+" / "+Engine.F(result.Valid?result.Actual:p.Ratio)+":1"+(p.Kind==3&&result.Stages.Count>1?" / Ступеней: "+result.Stages.Count:"")+(MultiCycloid.Is(p)?" / Ступеней: "+p.CycloidStages:"")+(p.Kind==0&&result.Pins>0?(p.IntegratedRing?" / Зацепов: ":" / Роликов: ")+result.Pins:"");

   foreach(var kv in numbers)kv.Value.BackColor=result.BadFields.Contains(kv.Key)?Color.MistyRose:Color.White;ShowGeometryIssues();

   banner.BackColor=result.Valid?Color.FromArgb(234,244,242):Color.MistyRose;banner.ForeColor=result.Valid?Color.FromArgb(29,89,78):Color.Maroon;

   banner.Text=result.Valid?(p.Kind==0||Lid770.Active(p)?Engine.Scheme(p)+". ":"Фактическое отношение: "+Engine.F(result.Actual)+":1. ")+(Lid770.Active(p)?"Наружный корпус Ø"+Engine.F(Math.Max(p.Overall,p.Radius*2+p.Roller+2*p.Wall)+22):"Габарит: "+Engine.F(result.Width)+" × "+Engine.F(result.Height))+" мм; пакет ≈ "+Engine.F(result.Depth+(Lid770.Active(p)?6+Math.Max(.45,p.ModelGap):0))+" мм.\n"+(auto.Checked?"Геометрия подбирается под размер. ":"Ручные размеры. ")+"Проверки пройдены; прочность и ресурс не рассчитаны.":"Ошибки геометрии: "+result.Errors.Count+". Чертёж и экспорт выключены.\n"+string.Join("\n",result.Errors.Take(2));

   if(result.Valid&&Modular730.Is(p)){title.Text="Модульный планетарный · "+p.PlanetStages+" × 4";banner.Text=Modular730.Summary(result);}
   if(result.Valid&&result.Engineering!=null&&result.Engineering.MultiInput){title.Text="Дифференциальный · два входа · Уиллис";banner.Text="Входы: "+Engine.F(p.InputRpm)+" / "+Engine.F(p.SecondInputRpm)+" об/мин. Выход: "+Engine.F(result.Engineering.OutputRpm)+" об/мин.\nОдного передаточного числа и входного момента недостаточно для определения двухвходовой мощности.";}
   if(result.Valid&&result.Model.Valid){var full=result.Model.Bounds();banner.Text+=(Modular730.Is(p)?"\nСборка без мотора: ":"\nПолная сборка с мотором: ")+Engine.F(full[1]-full[0])+" × "+Engine.F(full[3]-full[2])+" × "+Engine.F(full[5]-full[4])+" мм. STEP — все детали в миллиметрах.";}else if(result.Valid){banner.BackColor=Color.FromArgb(255,244,216);banner.ForeColor=Color.FromArgb(115,75,12);banner.Text="Рабочие профили рассчитаны, но 3D-сборка не построена.\n"+string.Join(";",result.Model.Errors.Take(1))+"\nВыберите набор размеров заново или нажмите «Сбросить 3D» для параметров корпуса и опор.";}

   metrics.Rows.Clear();if(result.Model.Valid){var bounds=result.Model.Bounds();result.Metric("Полная 3D-сборка, с мотором",Engine.F(bounds[1]-bounds[0])+" × "+Engine.F(bounds[3]-bounds[2])+" × "+Engine.F(bounds[5]-bounds[4])+" мм");result.Metric("Компонентов 3D",result.Model.Parts.Count.ToString());}foreach(var row in result.Metrics)metrics.Rows.Add(row);bom.Rows.Clear();foreach(var item in result.Items)bom.Rows.Add(item.Name,item.Size,item.Qty,item.Status);metrics.ClearSelection();bom.ClearSelection();

   var text=new StringBuilder();text.AppendLine(result.Valid?"БАЗОВЫЕ ГЕОМЕТРИЧЕСКИЕ ПРОВЕРКИ ПРОЙДЕНЫ":"ОШИБКИ ГЕОМЕТРИИ");foreach(string x in result.Errors)text.AppendLine("\r\n• "+x);text.AppendLine("\r\nСХЕМА И ДОПУЩЕНИЯ");foreach(string x in result.Notes)text.AppendLine("\r\n• "+x);text.AppendLine("\r\nПЕРЕД ИЗГОТОВЛЕНИЕМ\r\nНужны нагрузки, скорости, материал, допуски, КПД, осевая компоновка, маркировки подшипников и точный крепёж по CAD. Геометрия не подтверждает грузоподъёмность. Для двух дисков экспортируются оба профиля с отверстиями; осевые опоры и посадки нужно проверить в CAD.\r\n\r\nФормулы, источники и границы расчёта: Инструкция.md рядом с программой.");text.AppendLine("\r\nПОЛНАЯ 3D-СБОРКА");foreach(var e in result.Model.Errors)text.AppendLine("\r\n• Ошибка 3D: "+e);foreach(var n in result.Model.Notes)text.AppendLine("\r\n• "+n);notes.Text=text.ToString();

   bool profile=result.Valid&&(p.ExportScope==1||result.Model.Valid);step.Enabled=result.Valid&&result.Model.Valid;stepMenu.Enabled=step.Enabled;print.Enabled=step.Enabled;step.Text=p.ExportScope==2?"STEP для печати":"STEP сборка";dxf.Enabled=profile;svgMenu.Enabled=profile;dxfMenu.Enabled=profile;autoButton.Visible=true;reset3d.Enabled=result.Valid;run.Enabled=result.Valid&&(canvas.View<5||result.Model.Valid);fit.Enabled=result.Valid;view.Enabled=result.Valid;stageView.Enabled=result.Valid;UpdateCaption();csv.Text=result.Valid?"CSV деталей":"CSV черновик";

  }

  sealed class ViewOption {public int Id;public string Name;public ViewOption(int id,string name){Id=id;Name=name;}public override string ToString(){return Name;}}

  void RefreshViews(){

   int selected=canvas.View;var items=new List<ViewOption>{new ViewOption(0,"Рабочая передача сверху"),new ViewOption(5,"Полная 3D сборка"),new ViewOption(6,"Разнесённая 3D сборка")};if(p.Kind==0){items.Add(new ViewOption(1,"Только диск A"));if(p.Discs==2)items.Add(new ViewOption(2,"Только диск B"));items.Add(new ViewOption(3,"Осевой вид дисков"));}if(p.Kind==3&&result!=null&&result.Stages.Count>1)items.Add(new ViewOption(3,"Осевая схема ступеней"));if(p.Kind==4)items.Add(new ViewOption(3,"Осевой вид волнового"));if(p.Kind!=4&&p.BearingSimulation)items.Add(new ViewOption(4,"Подшипник крупно"));

   view.Items.Clear();foreach(var item in items)view.Items.Add(item);int index=items.FindIndex(x=>x.Id==selected);view.SelectedIndex=index<0?0:index;canvas.View=items[view.SelectedIndex].Id;

   int oldStage=canvas.StageIndex;stageView.Items.Clear();if(p.Kind==3&&result!=null&&result.Stages.Count>1)for(int j=0;j<result.Stages.Count;j++)stageView.Items.Add("Ступень "+(j+1)+" · "+Engine.F(result.Stages[j].Actual)+":1");stageView.Visible=stageView.Items.Count>1;if(stageView.Items.Count>0)stageView.SelectedIndex=Math.Min(oldStage,stageView.Items.Count-1);canvas.StageIndex=Math.Max(0,stageView.SelectedIndex);

  }

  bool HasChanges(){return savedState!=null&&(dirty||ReleaseSupport.Serialize(p)!=savedState);}

  void UpdateCaption(){Text="Gear Lab 7.7.0 · "+(string.IsNullOrEmpty(currentFile)?"Новый проект":Path.GetFileName(currentFile))+(HasChanges()?" *":"");}

  bool ConfirmChanges(){if(!HasChanges())return true;var answer=dialogs.Unsaved(this);return answer==DialogResult.No||answer==DialogResult.Yes&&SaveProject();}

  bool SaveProject(bool saveAs=false){if(!ReadControls())return false;Recalculate();string path=!saveAs&&!string.IsNullOrEmpty(currentFile)?currentFile:dialogs.Save(this,"gear.json",string.IsNullOrEmpty(currentFile)?"Редуктор_"+kinds[p.Kind]+(p.CycloidLayout==1?"_Micro":"")+"_"+Engine.N(p.Ratio)+"к1.gear.json":Path.GetFileName(currentFile));if(path==null)return false;return Attempt(()=>{ReleaseSupport.WriteText(path,ReleaseSupport.Serialize(p),new UTF8Encoding(true));currentFile=path;savedState=ReleaseSupport.Serialize(p);UpdateCaption();footer.Text="Проект сохранён: "+path;});}

  Parameters ParseProject(string text){var value=ReleaseSupport.Parse(text);foreach(var kv in numbers){var prop=typeof(Parameters).GetProperty(kv.Key);double v=Convert.ToDouble(prop.GetValue(value,null));if(double.IsNaN(v)||double.IsInfinity(v)||v<(kv.Key=="InputRpm"?(value.Kind>=5?-100000:.1):(double)kv.Value.Minimum)||v>(kv.Key=="InputRpm"?(value.Kind>=5?100000:3000):(double)kv.Value.Maximum)||Math.Abs(Math.Round(v,kv.Value.DecimalPlaces)-v)>1e-8)throw new Exception("Параметр "+kv.Key+" вне диапазона/точности поля. Проект не изменён.");}return value;}

  void OpenProject(){string path=dialogs.Open(this);if(path!=null)LoadProjectFile(path);}

  internal void LoadProjectFile(string path){Attempt(()=>{if(WaveProjectMigration.IsWaveFile(path)){if(!ConfirmChanges())return;Apply(WaveProjectMigration.Read(path),false);currentFile=null;savedState=ReleaseSupport.Serialize(p);UpdateCaption();return;}if(new FileInfo(path).Length>131072)throw new Exception("Файл проекта больше 128 КБ.");var next=ParseProject(File.ReadAllText(path,Encoding.UTF8));if(!ConfirmChanges())return;Apply(next,next.AutoFit);currentFile=Path.GetFullPath(path);savedState=ReleaseSupport.Serialize(p);UpdateCaption();footer.Text="Открыт проект: "+currentFile;});}

  void ShowModelView(int id){int index=view.Items.Cast<ViewOption>().ToList().FindIndex(v=>v.Id==id);if(index>=0)view.SelectedIndex=index;}

  internal void ShowFullModel(){ShowModelView(5);}

  bool Attempt(Action action){try{action();return true;}catch(Exception ex){dialogs.Info(this,ex.Message,"Не удалось выполнить действие");return false;}}

  void Export(string type){if(p.Kind>=5&&type=="step"){ExportTransmissionStep();return;}if(p.Kind==4&&type=="step"){ExportWaveStep();return;}if(!ReadControls())return;Recalculate();if((type=="step"||p.ExportScope!=1)&&result.Valid&&!result.Model.Valid){dialogs.Info(this,"Полная модель не построена: "+string.Join(";",result.Model.Errors)+"\nУточните параметры 3D или выберите экспорт рабочих профилей.","Экспорт");return;}if(type!="csv"&&!result.Valid){dialogs.Info(this,"Эскиз доступен только после исправления ошибок геометрии.","Экспорт");return;}

   string file=(result.Valid?"Редуктор_":"ЧЕРНОВИК_")+kinds[p.Kind]+(p.CycloidLayout==1?"_Micro":"")+"_"+Engine.N(p.Ratio)+"к1"+(p.Kind==0?(p.RingOutput?"_кольцо":"_центр"):"")+"."+type;string path=dialogs.Save(this,type,file);if(path!=null)Attempt(()=>{Cursor=Cursors.WaitCursor;try{ReleaseSupport.Export(result,type,path);}finally{Cursor=Cursors.Default;}footer.Text="Экспорт сохранён: "+path;});

  }

  internal void Regression(){

   Action<bool,string> assert=(ok,message)=>{if(!ok)throw new Exception("UI: "+message);};

   Apply(new Parameters{Ratio=60,RingOutput=true,Radius=34,Roller=7,Eccentric=1.92},false);assert(!result.Valid&&!dxf.Enabled&&!run.Enabled,"screenshot invalid geometry gate");assert(banner.Text.Contains("Ошибки")&&banner.Text.Contains("Нужно R >"),"visible correction message");

   updating=true;numbers["Radius"].Text="34.5";updating=false;assert(ReadControls()&&Math.Abs(p.Radius-34.5)<1e-9,"decimal point in Russian UI");updating=true;numbers["Radius"].Text="34,75";updating=false;assert(ReadControls()&&Math.Abs(p.Radius-34.75)<1e-9,"decimal comma");

   double old=p.Radius;updating=true;numbers["Radius"].Text="не число";updating=false;assert(!ReadControls()&&p.Radius==old&&!dxf.Enabled,"bad input preserves model");numbers["Radius"].Commit(34);dirty=false;

   Apply(new Parameters{Ratio=60,RingOutput=true,OutputPins=16},true);assert(result.Valid&&p.OutputPins==16&&numbers["Radius"].Value==(decimal)p.Radius,"autosize sync");assert(!numbers["Radius"].Enabled&&numbers["Roller"].Enabled,"auto-derived edit controls");

   double previousRoller=p.Roller;numbers["Roller"].UpButton();assert(Math.Abs(p.Roller-previousRoller-.1)<1e-8,"numeric up arrow commits new value");numbers["Roller"].DownButton();assert(Math.Abs(p.Roller-previousRoller)<1e-8,"numeric down arrow");

   updating=true;numbers["Ratio"].Text="30";updating=false;assert(ReadControls(),"pending ratio commit before export/save");Recalculate();assert(result.Pins==30&&p.Ratio==30,"fresh result");

   assert(sliders["Radius"].Maximum==100000&&sliders["Ratio"].Maximum==20000,"full slider range");

   bool rejected=false;try{ParseProject("{\"Radius\":1001}");}catch{rejected=true;}assert(rejected,"reject out-of-range project instead of clamp");

   var legacy=ParseProject("{\"Ratio\":20}");assert(!legacy.RingOutput,"legacy project retains scheme");

   Apply(new Parameters{Kind=1,Ratio=2,Teeth=20,Module=1},false);assert(result.Valid&&run.Enabled&&dxf.Enabled,"noncycloidal controls");

   for(int k=0;k<4;k++){Apply(Engine.Starter(k),true);assert(result.Valid&&run.Enabled&&dxf.Enabled,"all starters animate/export "+k);assert(VisibleField("Overall")&&VisibleField("MotorMount"),"shared sizing fields "+k);var loaded=ParseProject(new JavaScriptSerializer().Serialize(p));assert(loaded.MotorPreset==2&&loaded.BearingSimulation,"v4 project roundtrip");}

   Apply(Engine.Starter(0),true);dual.Checked=false;assert(p.Discs==1&&result.Valid,"single disc switch");dual.Checked=true;assert(p.Discs==2&&result.Valid,"twin disc switch");

   numbers["Overall"].Commit(100);CommitAndCalculate();assert(result.Valid&&Math.Abs(result.Width-100)<.03,"overall edit changes geometry");

   Apply(Engine.Starter(1),true);numbers["Ratio"].Commit(2.5m);CommitAndCalculate();kind.SelectedIndex=2;assert(p.Kind==2&&result.Valid,"switch type gets independent starter");kind.SelectedIndex=1;assert(p.Kind==1&&p.Ratio==2.5&&result.Valid,"switch type restores parameters");Legacy750(1);assert(p.Overall==60&&result.Valid&&p.MotorFrame==42.3,"apply preset through UI");

  }

 }

}

