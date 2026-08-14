using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Anarquia {
  internal static class Native {
    internal const int WH_MOUSE_LL=14,WM_HOTKEY=0x0312,WM_NCLBUTTONDOWN=0x00A1,HTCAPTION=2;
    internal const int WM_LBUTTONDOWN=0x0201,WM_LBUTTONUP=0x0202,WM_RBUTTONDOWN=0x0204,WM_RBUTTONUP=0x0205;
    internal const uint MOUSEEVENTF_LEFTDOWN=0x0002,MOUSEEVENTF_LEFTUP=0x0004,MOUSEEVENTF_RIGHTDOWN=0x0008,MOUSEEVENTF_RIGHTUP=0x0010;
    internal delegate IntPtr MouseHookProc(int code,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SetWindowsHookEx(int idHook,MouseHookProc callback,IntPtr module,uint threadId);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr wParam,IntPtr lParam);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string moduleName);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")] internal static extern uint SendInput(uint count,INPUT[] input,int size);
    [DllImport("user32.dll")] internal static extern bool GetCursorInfo(ref CURSORINFO info);
    [DllImport("user32.dll")] internal static extern IntPtr LoadCursor(IntPtr instance,IntPtr cursorName);
    [DllImport("user32.dll")] internal static extern int GetMessage(out MSG message,IntPtr window,uint minimum,uint maximum);
    [DllImport("user32.dll")] internal static extern bool PostThreadMessage(uint threadId,uint message,IntPtr wParam,IntPtr lParam);
    [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();
    [DllImport("winmm.dll")] internal static extern uint timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] internal static extern uint timeEndPeriod(uint period);

    [StructLayout(LayoutKind.Sequential)] internal struct POINT { internal int x,y; }
    [StructLayout(LayoutKind.Sequential)] internal struct CURSORINFO { internal int size,flags; internal IntPtr cursor; internal POINT position; }
    [StructLayout(LayoutKind.Sequential)] internal struct INPUT { internal uint type; internal MOUSEINPUT mouse; }
    [StructLayout(LayoutKind.Sequential)] internal struct MOUSEINPUT { internal int dx,dy; internal uint mouseData,dwFlags,time; internal UIntPtr extraInfo; }
    [StructLayout(LayoutKind.Sequential)] internal struct MSG { internal IntPtr window; internal uint message; internal UIntPtr wParam; internal IntPtr lParam; internal uint time; internal POINT point; }
  }

  internal static class Theme {
    internal static readonly Color Background=Color.FromArgb(8,8,10);
    internal static readonly Color Header=Color.FromArgb(11,11,14);
    internal static readonly Color Card=Color.FromArgb(18,18,22);
    internal static readonly Color CardAlt=Color.FromArgb(25,25,30);
    internal static readonly Color Border=Color.FromArgb(55,37,42);
    internal static readonly Color Text=Color.FromArgb(241,243,248);
    internal static readonly Color Muted=Color.FromArgb(139,145,162);
    internal static readonly Color Accent=Color.FromArgb(235,45,65);
    internal static readonly Color Accent2=Color.FromArgb(255,82,98);
    internal static readonly Color Danger=Color.FromArgb(255,72,88);
    internal static GraphicsPath Rounded(Rectangle r,int radius){
      int d=radius*2; GraphicsPath p=new GraphicsPath();
      p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
      p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
    }
  }

  internal sealed class ToggleSwitch:Control {
    bool value;
    internal event EventHandler ValueChanged;
    internal bool Value { get{return value;} set{if(this.value==value)return;this.value=value;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);} }
    internal ToggleSwitch(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);Size=new Size(46,24);Cursor=Cursors.Hand;}
    protected override void OnClick(EventArgs e){Value=!Value;base.OnClick(e);}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Rectangle r=new Rectangle(0,1,Width-1,Height-2);using(GraphicsPath p=Theme.Rounded(r,Height/2)){using(SolidBrush b=new SolidBrush(Value?Theme.Accent2:Color.FromArgb(58,61,73)))e.Graphics.FillPath(b,p);}int x=Value?Width-21:4;using(SolidBrush b=new SolidBrush(Color.White))e.Graphics.FillEllipse(b,x,4,16,16);}
  }

  internal sealed class ValueSlider:Control {
    int minimum=1,maximum=30,value=12; bool dragging;
    internal event EventHandler ValueChanged;
    internal int Minimum {get{return minimum;}set{minimum=value;Value=this.value;}}
    internal int Maximum {get{return maximum;}set{maximum=value;Value=this.value;}}
    internal int Value {get{return value;}set{int v=Math.Max(minimum,Math.Min(maximum,value));if(this.value==v)return;this.value=v;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
    internal string Suffix {get;set;}
    internal ValueSlider(){Suffix="";SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);Height=38;Cursor=Cursors.Hand;}
    protected override void OnMouseDown(MouseEventArgs e){dragging=true;SetFromX(e.X);base.OnMouseDown(e);}
    protected override void OnMouseMove(MouseEventArgs e){if(dragging)SetFromX(e.X);base.OnMouseMove(e);}
    protected override void OnMouseUp(MouseEventArgs e){dragging=false;base.OnMouseUp(e);}
    void SetFromX(int x){int usable=Math.Max(1,Width-18);double ratio=Math.Max(0,Math.Min(1,(x-9)/(double)usable));Value=minimum+(int)Math.Round(ratio*(maximum-minimum));}
    protected override void OnPaint(PaintEventArgs e){
      e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;int y=19,usable=Width-18;float ratio=(value-minimum)/(float)Math.Max(1,maximum-minimum);int knob=9+(int)(usable*ratio);
      using(Pen p=new Pen(Color.FromArgb(55,59,72),6)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;e.Graphics.DrawLine(p,9,y,Width-9,y);}
      using(Pen p=new Pen(Theme.Accent,6)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;e.Graphics.DrawLine(p,9,y,knob,y);}
      using(SolidBrush glow=new SolidBrush(Color.FromArgb(40,Theme.Accent)))e.Graphics.FillEllipse(glow,knob-10,y-10,20,20);
      using(SolidBrush b=new SolidBrush(Color.White))e.Graphics.FillEllipse(b,knob-6,y-6,12,12);
    }
  }

  internal sealed class CardPanel:Panel {
    internal CardPanel(){BackColor=Theme.Card;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnResize(EventArgs e){base.OnResize(e);using(GraphicsPath p=Theme.Rounded(new Rectangle(0,0,Width,Height),14))Region=new Region(p);}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(GraphicsPath p=Theme.Rounded(new Rectangle(0,0,Width-1,Height-1),14))using(Pen pen=new Pen(Theme.Border))e.Graphics.DrawPath(pen,p);}
  }

  internal sealed class RoundedButton:Button {
    internal int Radius=9;
    internal RoundedButton(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
    protected override void OnResize(EventArgs e){base.OnResize(e);if(Width>0&&Height>0)using(GraphicsPath p=Theme.Rounded(new Rectangle(0,0,Width,Height),Radius))Region=new Region(p);}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Color fill=BackColor;if(ClientRectangle.Contains(PointToClient(Cursor.Position)))fill=Color.FromArgb(Math.Min(255,fill.R+12),Math.Min(255,fill.G+12),Math.Min(255,fill.B+12));using(GraphicsPath p=Theme.Rounded(new Rectangle(0,0,Width-1,Height-1),Radius)){using(SolidBrush b=new SolidBrush(fill))e.Graphics.FillPath(b,p);using(Pen pen=new Pen(FlatAppearance.BorderColor))e.Graphics.DrawPath(pen,p);}TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
  }

  internal sealed class AudioFeedback:IDisposable {
    readonly AutoResetEvent wake=new AutoResetEvent(false); readonly Thread worker; volatile bool running=true; int pending; volatile string profile="GPro";
    readonly SoundPlayer gpro,logitech,razer;
    internal AudioFeedback(string appFolder){
      gpro=CreatePlayer(appFolder,"GPro.wav",1150,12);logitech=CreatePlayer(appFolder,"Logitech.wav",1500,9);razer=CreatePlayer(appFolder,"Razer.wav",900,15);
      worker=new Thread(Loop);worker.IsBackground=true;worker.Name="AnarquiaAudio";worker.Priority=ThreadPriority.BelowNormal;worker.Start();
    }
    SoundPlayer CreatePlayer(string folder,string file,int hz,int lengthMs){string path=Path.Combine(folder,"Sounds",file);if(File.Exists(path))return new SoundPlayer(path);return new SoundPlayer(new MemoryStream(BuildClickWave(hz,lengthMs)));}
    byte[] BuildClickWave(int frequency,int milliseconds){
      const int sampleRate=22050;int samples=Math.Max(1,sampleRate*milliseconds/1000);byte[] pcm=new byte[samples*2];Random r=new Random(frequency+milliseconds);
      for(int i=0;i<samples;i++){double decay=1.0-i/(double)samples;double tone=Math.Sin(2*Math.PI*frequency*i/sampleRate);short v=(short)((tone*.55+(r.NextDouble()*2-1)*.45)*decay*10000);pcm[i*2]=(byte)(v&255);pcm[i*2+1]=(byte)((v>>8)&255);}
      byte[] wav=new byte[44+pcm.Length];Encoding.ASCII.GetBytes("RIFF").CopyTo(wav,0);BitConverter.GetBytes(36+pcm.Length).CopyTo(wav,4);Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav,8);BitConverter.GetBytes(16).CopyTo(wav,16);BitConverter.GetBytes((short)1).CopyTo(wav,20);BitConverter.GetBytes((short)1).CopyTo(wav,22);BitConverter.GetBytes(sampleRate).CopyTo(wav,24);BitConverter.GetBytes(sampleRate*2).CopyTo(wav,28);BitConverter.GetBytes((short)2).CopyTo(wav,32);BitConverter.GetBytes((short)16).CopyTo(wav,34);Encoding.ASCII.GetBytes("data").CopyTo(wav,36);BitConverter.GetBytes(pcm.Length).CopyTo(wav,40);pcm.CopyTo(wav,44);return wav;
    }
    internal void SetProfile(string value){profile=value;}
    internal void NotifyClick(){Interlocked.Exchange(ref pending,1);wake.Set();}
    void Loop(){while(running){wake.WaitOne();if(!running)break;if(Interlocked.Exchange(ref pending,0)==0)continue;try{if(profile=="Logitech")logitech.Play();else if(profile=="Razer")razer.Play();else gpro.Play();}catch{}}}
    public void Dispose(){running=false;wake.Set();if(worker!=null&&worker.IsAlive)worker.Join(250);wake.Dispose();gpro.Dispose();logitech.Dispose();razer.Dispose();}
  }

  internal sealed class ClickEngine:IDisposable {
    readonly AutoResetEvent wake=new AutoResetEvent(false); readonly Thread thread; readonly AudioFeedback audio; readonly Func<bool> allowed;
    volatile bool running=true,enabled,hold=true,left=true,physicalLeft,physicalRight,sound;
    volatile int baseCps=12,variation=2;
    internal ClickEngine(AudioFeedback audio,Func<bool> allowed){this.audio=audio;this.allowed=allowed;thread=new Thread(Loop);thread.IsBackground=true;thread.Name="AnarquiaClickEngine";thread.Priority=ThreadPriority.BelowNormal;thread.Start();}
    internal void Configure(bool enabled,bool hold,bool left,int cps,int variation,bool sound){this.enabled=enabled;this.hold=hold;this.left=left;this.baseCps=cps;this.variation=variation;this.sound=sound;wake.Set();}
    internal void SetPhysical(bool leftButton,bool down){if(leftButton)physicalLeft=down;else physicalRight=down;wake.Set();}
    internal bool IsFiring {get{return enabled&&(!hold||(left?physicalLeft:physicalRight));}}
    void Loop(){
      Random random=new Random(unchecked(Environment.TickCount*31));long frequency=Stopwatch.Frequency,next=0;
      while(running){
        bool held=!hold||(left?physicalLeft:physicalRight);
        if(!enabled){next=0;wake.WaitOne();continue;}
        if(!held){next=0;wake.WaitOne();continue;}
        if(!allowed()){next=0;wake.WaitOne(25);continue;}
        long now=Stopwatch.GetTimestamp();if(next==0||now>next+frequency)next=now;
        if(now<next){int waitMs=Math.Max(1,(int)Math.Ceiling((next-now)*1000.0/frequency));if(wake.WaitOne(waitMs))continue;}
        if(!running||!enabled||(hold&&!(left?physicalLeft:physicalRight))||!allowed()){next=0;continue;}
        SendClick(left);if(sound)audio.NotifyClick();
        int low=Math.Max(1,baseCps-variation),high=Math.Max(low,baseCps+variation);double cps=low+(high-low)*random.NextDouble();
        double humanNoise=0.965+random.NextDouble()*0.07;next=Stopwatch.GetTimestamp()+(long)(frequency/(cps*humanNoise));
      }
    }
    void SendClick(bool leftButton){uint down=leftButton?Native.MOUSEEVENTF_LEFTDOWN:Native.MOUSEEVENTF_RIGHTDOWN,up=leftButton?Native.MOUSEEVENTF_LEFTUP:Native.MOUSEEVENTF_RIGHTUP;Native.INPUT[] inputs=new Native.INPUT[2];inputs[0].type=0;inputs[0].mouse.dwFlags=down;inputs[1].type=0;inputs[1].mouse.dwFlags=up;Native.SendInput(2,inputs,Marshal.SizeOf(typeof(Native.INPUT)));}
    public void Dispose(){running=false;wake.Set();if(thread.IsAlive)thread.Join(500);wake.Dispose();}
  }

  internal sealed class PhysicalMouseMonitor:IDisposable {
    readonly Action<bool,bool> stateChanged; readonly ManualResetEvent ready=new ManualResetEvent(false); readonly Thread thread;
    Native.MouseHookProc hookProc; IntPtr hook; uint threadId; volatile bool disposed;
    internal PhysicalMouseMonitor(Action<bool,bool> stateChanged){this.stateChanged=stateChanged;thread=new Thread(Run);thread.IsBackground=true;thread.Name="AnarquiaMouseMonitor";thread.Priority=ThreadPriority.Normal;thread.Start();ready.WaitOne(1000);}
    void Run(){threadId=Native.GetCurrentThreadId();hookProc=Hook;hook=Native.SetWindowsHookEx(Native.WH_MOUSE_LL,hookProc,Native.GetModuleHandle(null),0);ready.Set();Native.MSG message;while(Native.GetMessage(out message,IntPtr.Zero,0,0)>0){}if(hook!=IntPtr.Zero)Native.UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
    IntPtr Hook(int code,IntPtr wParam,IntPtr lParam){if(code>=0){int msg=wParam.ToInt32();if(msg==Native.WM_LBUTTONDOWN||msg==Native.WM_LBUTTONUP||msg==Native.WM_RBUTTONDOWN||msg==Native.WM_RBUTTONUP){int flags=Marshal.ReadInt32(lParam,12);if((flags&3)==0)stateChanged(msg==Native.WM_LBUTTONDOWN||msg==Native.WM_LBUTTONUP,msg==Native.WM_LBUTTONDOWN||msg==Native.WM_RBUTTONDOWN);}}return Native.CallNextHookEx(hook,code,wParam,lParam);}
    public void Dispose(){if(disposed)return;disposed=true;if(threadId!=0)Native.PostThreadMessage(threadId,0x0012,IntPtr.Zero,IntPtr.Zero);if(thread.IsAlive)thread.Join(500);ready.Dispose();}
  }

  internal sealed class MainForm:Form {
    ToggleSwitch leftEnabledToggle,rightEnabledToggle,randomToggle,holdToggle,soundToggle,inventoryToggle,gameOnlyToggle;
    ValueSlider leftCpsSlider,rightCpsSlider,variationSlider;
    Label leftCpsValue,rightCpsValue,variationValue,statusText,statusDot,targetText;
    Button leftBindText,rightBindText,hideBindText;
    ComboBox soundProfile;
    Keys leftKey=Keys.F6,rightKey=Keys.F7,hideKey=Keys.Insert; int bindingMode;
    bool closing,hiddenByKey; uint selectedProcessId; string selectedProcessName="";
    AudioFeedback audio; ClickEngine leftEngine,rightEngine; PhysicalMouseMonitor mouseMonitor;
    NotifyIcon tray; System.Windows.Forms.Timer uiTimer,captureTimer; int captureCountdown;
    readonly object targetCacheLock=new object(); long targetCacheUntil; bool targetCacheValue; uint cachedProcessId; string cachedProcessName="";

    internal MainForm(){
      Text="ANARQUIA";ClientSize=new Size(940,620);MinimumSize=MaximumSize=Size;StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Arial",9F);KeyPreview=true;
      using(GraphicsPath p=Theme.Rounded(new Rectangle(0,0,Width,Height),18))Region=new Region(p);
      BuildUi();
      string appFolder=AppDomain.CurrentDomain.BaseDirectory;audio=new AudioFeedback(appFolder);leftEngine=new ClickEngine(audio,IsTargetAllowed);rightEngine=new ClickEngine(audio,IsTargetAllowed);
      mouseMonitor=new PhysicalMouseMonitor(delegate(bool isLeft,bool down){leftEngine.SetPhysical(isLeft,down);rightEngine.SetPhysical(isLeft,down);});
      tray=new NotifyIcon();tray.Text="ANARQUIA";tray.Icon=SystemIcons.Application;tray.Visible=false;tray.DoubleClick+=delegate{ShowGui();};
      uiTimer=new System.Windows.Forms.Timer();uiTimer.Interval=100;uiTimer.Tick+=delegate{UpdateStatus();};uiTimer.Start();
      KeyDown+=CaptureKey;
      FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!closing){e.Cancel=true;Shutdown();}};
      SyncEngine();
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RegisterBinds();}
    protected override void WndProc(ref Message m){if(m.Msg==Native.WM_HOTKEY){int id=m.WParam.ToInt32();if(id==1)leftEnabledToggle.Value=!leftEnabledToggle.Value;else if(id==2)rightEnabledToggle.Value=!rightEnabledToggle.Value;else if(id==3)ToggleGui();}base.WndProc(ref m);}

    void BuildUi(){
      Panel title=new Panel();title.Location=new Point(0,0);title.Size=new Size(940,72);title.BackColor=Theme.Header;title.MouseDown+=DragWindow;Controls.Add(title);
      Label logo=LabelAt("ANARQUIA",new Point(26,16),new Font("Arial",21F,FontStyle.Bold),Theme.Text);title.Controls.Add(logo);
      Label version=LabelAt("STABLE ENGINE  •  1.8.9",new Point(180,31),new Font("Arial",8F,FontStyle.Bold),Theme.Accent2);title.Controls.Add(version);
      Button minimize=HeaderButton("—",844);minimize.Click+=delegate{WindowState=FormWindowState.Minimized;};title.Controls.Add(minimize);
      Button close=HeaderButton("×",888);close.ForeColor=Theme.Danger;close.Click+=delegate{Shutdown();};title.Controls.Add(close);

      CardPanel core=Card("MOTORES INDEPENDENTES",new Point(24,94),new Size(568,300));Controls.Add(core);
      core.Controls.Add(LabelAt("CLIQUE ESQUERDO",new Point(24,57),new Font("Arial",9F,FontStyle.Bold),Theme.Text));leftEnabledToggle=new ToggleSwitch();leftEnabledToggle.Location=new Point(218,52);core.Controls.Add(leftEnabledToggle);
      core.Controls.Add(LabelAt("CPS",new Point(24,101),new Font("Arial",8F,FontStyle.Bold),Theme.Muted));leftCpsValue=LabelAt("12 CPS",new Point(205,98),new Font("Arial",9F,FontStyle.Bold),Theme.Text);core.Controls.Add(leftCpsValue);
      leftCpsSlider=new ValueSlider();leftCpsSlider.Location=new Point(24,122);leftCpsSlider.Width=230;leftCpsSlider.Minimum=1;leftCpsSlider.Maximum=30;leftCpsSlider.Value=12;leftCpsSlider.ValueChanged+=delegate{leftCpsValue.Text=leftCpsSlider.Value+" CPS";SyncEngine();};core.Controls.Add(leftCpsSlider);
      core.Controls.Add(LabelAt("CLIQUE DIREITO",new Point(304,57),new Font("Arial",9F,FontStyle.Bold),Theme.Text));rightEnabledToggle=new ToggleSwitch();rightEnabledToggle.Location=new Point(498,52);core.Controls.Add(rightEnabledToggle);
      core.Controls.Add(LabelAt("CPS",new Point(304,101),new Font("Arial",8F,FontStyle.Bold),Theme.Muted));rightCpsValue=LabelAt("10 CPS",new Point(485,98),new Font("Arial",9F,FontStyle.Bold),Theme.Text);core.Controls.Add(rightCpsValue);
      rightCpsSlider=new ValueSlider();rightCpsSlider.Location=new Point(304,122);rightCpsSlider.Width=230;rightCpsSlider.Minimum=1;rightCpsSlider.Maximum=30;rightCpsSlider.Value=10;rightCpsSlider.ValueChanged+=delegate{rightCpsValue.Text=rightCpsSlider.Value+" CPS";SyncEngine();};core.Controls.Add(rightCpsSlider);
      randomToggle=AddToggle(core,"Randomização humana","Varia o intervalo a cada clique",24,190,true);
      variationSlider=new ValueSlider();variationSlider.Location=new Point(302,204);variationSlider.Width=232;variationSlider.Minimum=0;variationSlider.Maximum=6;variationSlider.Value=2;variationSlider.ValueChanged+=delegate{variationValue.Text="±"+variationSlider.Value+" CPS";SyncEngine();};core.Controls.Add(variationSlider);
      variationValue=LabelAt("±2 CPS",new Point(458,184),new Font("Arial",9F),Theme.Text);core.Controls.Add(variationValue);
      holdToggle=AddToggle(core,"Hold to Click","Cada motor dispara apenas com seu botão físico pressionado",24,246,true);

      CardPanel behavior=Card("COMPORTAMENTO",new Point(612,94),new Size(304,300));Controls.Add(behavior);
      gameOnlyToggle=AddToggle(behavior,"Somente Minecraft","Vanilla, Forge e clientes populares",20,52,true);
      inventoryToggle=AddToggle(behavior,"Permitir no inventário","Desligado bloqueia menus, baús e chat",20,111,false);
      soundToggle=AddToggle(behavior,"Sons de clique","Reprodução assíncrona sem fila",20,170,false);
      behavior.Controls.Add(LabelAt("PERFIL DE SOM",new Point(20,226),new Font("Arial",8F),Theme.Muted));
      soundProfile=new ComboBox();soundProfile.Location=new Point(20,250);soundProfile.Size=new Size(262,30);soundProfile.DropDownStyle=ComboBoxStyle.DropDownList;soundProfile.FlatStyle=FlatStyle.Flat;soundProfile.BackColor=Theme.CardAlt;soundProfile.ForeColor=Theme.Text;soundProfile.Items.AddRange(new object[]{"GPro","Logitech","Razer"});soundProfile.SelectedIndex=0;soundProfile.SelectedIndexChanged+=delegate{audio.SetProfile(soundProfile.SelectedItem.ToString());};behavior.Controls.Add(soundProfile);

      CardPanel binds=Card("ATALHOS GLOBAIS",new Point(24,414),new Size(352,178));Controls.Add(binds);
      binds.Controls.Add(LabelAt("Motor esquerdo",new Point(22,50),new Font("Arial",8.5F),Theme.Muted));
      Button leftBind=ActionButton("F6",new Point(208,42),new Size(120,30));leftBindText=leftBind;leftBind.Click+=delegate{BeginBind(1);};binds.Controls.Add(leftBind);
      binds.Controls.Add(LabelAt("Motor direito",new Point(22,91),new Font("Arial",8.5F),Theme.Muted));
      Button rightBind=ActionButton("F7",new Point(208,83),new Size(120,30));rightBindText=rightBind;rightBind.Click+=delegate{BeginBind(2);};binds.Controls.Add(rightBind);
      binds.Controls.Add(LabelAt("Ocultar / mostrar",new Point(22,132),new Font("Arial",8.5F),Theme.Muted));
      Button hideBind=ActionButton("INSERT",new Point(208,124),new Size(120,30));hideBindText=hideBind;hideBind.Click+=delegate{BeginBind(3);};binds.Controls.Add(hideBind);

      CardPanel target=Card("COMPATIBILIDADE",new Point(396,414),new Size(360,178));Controls.Add(target);
      targetText=LabelAt("Detecção automática de clientes",new Point(22,54),new Font("Arial",9F),Theme.Muted);targetText.AutoSize=false;targetText.Size=new Size(316,38);target.Controls.Add(targetText);
      Button capture=ActionButton("SELECIONAR JANELA (3s)",new Point(22,108),new Size(316,36));capture.Click+=delegate{BeginWindowCapture();};target.Controls.Add(capture);

      CardPanel status=Card("STATUS",new Point(776,414),new Size(140,178));Controls.Add(status);
      statusDot=LabelAt("●",new Point(52,49),new Font("Arial",22F),Theme.Muted);status.Controls.Add(statusDot);
      statusText=LabelAt("INATIVO",new Point(16,98),new Font("Arial",9F),Theme.Muted);statusText.AutoSize=false;statusText.Size=new Size(108,28);statusText.TextAlign=ContentAlignment.MiddleCenter;status.Controls.Add(statusText);
      status.Controls.Add(LabelAt("F6 ESQ • F7 DIR",new Point(20,139),new Font("Arial",7.5F),Theme.Muted));

      EventHandler sync=delegate{SyncEngine();};leftEnabledToggle.ValueChanged+=sync;rightEnabledToggle.ValueChanged+=sync;randomToggle.ValueChanged+=sync;holdToggle.ValueChanged+=sync;soundToggle.ValueChanged+=sync;inventoryToggle.ValueChanged+=sync;gameOnlyToggle.ValueChanged+=sync;
    }
    CardPanel Card(string title,Point location,Size size){CardPanel p=new CardPanel();p.Location=location;p.Size=size;p.Controls.Add(LabelAt(title,new Point(22,18),new Font("Arial",9F),Theme.Text));return p;}
    ToggleSwitch AddToggle(Control parent,string title,string description,int x,int y,bool initial){ToggleSwitch t=new ToggleSwitch();t.Location=new Point(parent.Width-70,y);t.Value=initial;parent.Controls.Add(t);parent.Controls.Add(LabelAt(title,new Point(x,y-2),new Font("Arial",9F),Theme.Text));parent.Controls.Add(LabelAt(description,new Point(x,y+21),new Font("Arial",7.8F),Theme.Muted));return t;}
    Label LabelAt(string text,Point location,Font font,Color color){return new Label{Text=text,AutoSize=true,Location=location,Font=font,ForeColor=color,BackColor=Color.Transparent};}
    Button HeaderButton(string text,int x){RoundedButton b=new RoundedButton();b.Radius=9;b.Text=text;b.Location=new Point(x,16);b.Size=new Size(36,36);b.BackColor=Theme.Card;b.FlatAppearance.BorderColor=Theme.Border;b.ForeColor=Theme.Text;b.Font=new Font("Arial",12F);b.Cursor=Cursors.Hand;return b;}
    Button ActionButton(string text,Point location,Size size){RoundedButton b=new RoundedButton();b.Radius=9;b.Text=text;b.Location=location;b.Size=size;b.FlatAppearance.BorderColor=Theme.Border;b.BackColor=Theme.CardAlt;b.ForeColor=Theme.Text;b.Font=new Font("Arial",8F);b.Cursor=Cursors.Hand;return b;}
    void DragWindow(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){Native.ReleaseCapture();Native.SendMessage(Handle,Native.WM_NCLBUTTONDOWN,(IntPtr)Native.HTCAPTION,IntPtr.Zero);}}

    void SyncEngine(){if(leftEngine==null||rightEngine==null)return;int variation=randomToggle.Value?variationSlider.Value:0;leftEngine.Configure(leftEnabledToggle.Value,holdToggle.Value,true,leftCpsSlider.Value,variation,soundToggle.Value);rightEngine.Configure(rightEnabledToggle.Value,holdToggle.Value,false,rightCpsSlider.Value,variation,soundToggle.Value);}
    bool IsTargetAllowed(){
      long now=Stopwatch.GetTimestamp();lock(targetCacheLock){if(now<targetCacheUntil)return targetCacheValue;}
      IntPtr foreground=Native.GetForegroundWindow();if(foreground==IntPtr.Zero||foreground==Handle)return false;uint pid;Native.GetWindowThreadProcessId(foreground,out pid);
      StringBuilder text=new StringBuilder(512);Native.GetWindowText(foreground,text,text.Capacity);string title=text.ToString();string process=cachedProcessName;if(pid!=cachedProcessId){try{process=Process.GetProcessById((int)pid).ProcessName;}catch{process="";}cachedProcessId=pid;cachedProcessName=process;}
      bool selected=selectedProcessId!=0&&pid==selectedProcessId;
      bool known=Contains(title,"Minecraft")||Contains(title,"Lunar Client")||Contains(title,"Badlion")||Contains(title,"Feather")||Contains(title,"LWJGL")||Contains(process,"javaw")||Contains(process,"Lunar Client")||Contains(process,"Badlion")||Contains(process,"Feather");
      bool result=true;if(gameOnlyToggle.Value&&!selected&&!known)result=false;else if((selected||known)&&!inventoryToggle.Value&&MenuCursorVisible())result=false;
      lock(targetCacheLock){targetCacheValue=result;targetCacheUntil=now+Stopwatch.Frequency/20;}return result;
    }
    bool MenuCursorVisible(){Native.CURSORINFO info=new Native.CURSORINFO();info.size=Marshal.SizeOf(typeof(Native.CURSORINFO));if(!Native.GetCursorInfo(ref info)||(info.flags&1)==0)return false;IntPtr arrow=Native.LoadCursor(IntPtr.Zero,(IntPtr)32512),ibeam=Native.LoadCursor(IntPtr.Zero,(IntPtr)32513),hand=Native.LoadCursor(IntPtr.Zero,(IntPtr)32649);return info.cursor==arrow||info.cursor==ibeam||info.cursor==hand;}
    bool Contains(string value,string fragment){return value!=null&&value.IndexOf(fragment,StringComparison.OrdinalIgnoreCase)>=0;}

    void BeginBind(int mode){bindingMode=mode;if(mode==1)leftBindText.Text="PRESSIONE...";else if(mode==2)rightBindText.Text="PRESSIONE...";else hideBindText.Text="PRESSIONE...";Activate();}
    void CaptureKey(object sender,KeyEventArgs e){if(bindingMode==0)return;if(e.KeyCode==Keys.Escape){bindingMode=0;leftBindText.Text=KeyName(leftKey);rightBindText.Text=KeyName(rightKey);hideBindText.Text=KeyName(hideKey);return;}if(bindingMode==1){leftKey=e.KeyCode;leftBindText.Text=KeyName(leftKey);}else if(bindingMode==2){rightKey=e.KeyCode;rightBindText.Text=KeyName(rightKey);}else{hideKey=e.KeyCode;hideBindText.Text=KeyName(hideKey);}bindingMode=0;RegisterBinds();e.SuppressKeyPress=true;}
    string KeyName(Keys key){return key==Keys.Insert?"INSERT":key.ToString().ToUpperInvariant();}
    void RegisterBinds(){if(!IsHandleCreated)return;Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);Native.UnregisterHotKey(Handle,3);Native.RegisterHotKey(Handle,1,0,(uint)leftKey);Native.RegisterHotKey(Handle,2,0,(uint)rightKey);Native.RegisterHotKey(Handle,3,0,(uint)hideKey);}
    void ToggleGui(){if(Visible)HideGui();else ShowGui();}
    void HideGui(){hiddenByKey=true;Hide();tray.Visible=true;}
    void ShowGui(){hiddenByKey=false;Show();WindowState=FormWindowState.Normal;Activate();tray.Visible=false;}

    void BeginWindowCapture(){
      captureCountdown=3;targetText.Text="Alterne para o jogo — capturando em 3...";Hide();
      captureTimer=new System.Windows.Forms.Timer();captureTimer.Interval=1000;captureTimer.Tick+=delegate{captureCountdown--;if(captureCountdown>0){return;}captureTimer.Stop();captureTimer.Dispose();IntPtr window=Native.GetForegroundWindow();uint pid;Native.GetWindowThreadProcessId(window,out pid);StringBuilder title=new StringBuilder(512);Native.GetWindowText(window,title,title.Capacity);selectedProcessId=pid;try{selectedProcessName=Process.GetProcessById((int)pid).ProcessName;}catch{selectedProcessName=title.ToString();}Show();Activate();targetText.Text="Selecionado: "+(selectedProcessName.Length>28?selectedProcessName.Substring(0,28):selectedProcessName);};captureTimer.Start();
    }
    void UpdateStatus(){if(leftEngine==null||rightEngine==null)return;bool any=leftEnabledToggle.Value||rightEnabledToggle.Value;bool firing=leftEngine.IsFiring||rightEngine.IsFiring;if(!any){statusDot.ForeColor=Theme.Muted;statusText.ForeColor=Theme.Muted;statusText.Text="INATIVO";}else if(firing){statusDot.ForeColor=Theme.Accent2;statusText.ForeColor=Theme.Accent2;statusText.Text="CLICANDO";}else{statusDot.ForeColor=Theme.Accent;statusText.ForeColor=Theme.Accent;statusText.Text=hiddenByKey?"OCULTO":"ARMADO";}}
    void Shutdown(){if(closing)return;closing=true;if(uiTimer!=null)uiTimer.Stop();if(captureTimer!=null)captureTimer.Stop();Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);Native.UnregisterHotKey(Handle,3);if(mouseMonitor!=null)mouseMonitor.Dispose();if(leftEngine!=null)leftEngine.Dispose();if(rightEngine!=null)rightEngine.Dispose();if(audio!=null)audio.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();}Application.Exit();}
  }

  internal static class Program {
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());}
  }
}
