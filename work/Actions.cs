using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.RegularExpressions;

partial class Slate {
 static bool Removal(string text){
  return !string.IsNullOrEmpty(text)&&Regex.IsMatch(text,@"\bremove\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }

 static Brush PromptTint(string key,double opacity){
  var color=Palette.Get(key).Color;
  color.A=(byte)Math.Round(color.A*opacity);
  return new SolidColorBrush(color);
 }
 bool Confirm(string message){
  string verb=message.Split(' ')[0];
  switch(verb){

   case "Delete":return Prompt("Delete file",message,"Delete","trash-2");
   case "Clear":return Prompt("Clear editor",message,"Clear","eraser");
   case "Disconnect":return Prompt("Disconnect repository",message,"Disconnect","unlink");
   case "Replace":return Prompt("Replace existing content",message,"Replace","triangle-alert");
   case "Restore":return Prompt("Restore revision",message,"Restore","restore");
   case "Push":return Prompt("Push to origin",message,"Push","upload");
   case "Fast-forward":return Prompt("Pull from origin",message,"Pull","download");
   case "Unstage":return Prompt("Unstage changes",message,"Unstage","minus");
   case "Save":return Prompt("Stage changes",message,"Save and stage","check-check");
   default:return Prompt("Confirm changes",message,"Continue","check");
  }
 }
 void NoticeDialog(string message,string title="Slate"){
  Prompt(title,message,"OK","info",null);
 }
 bool Prompt(string title,string message,string action,string glyph,string cancel="Cancel",Action alternative=null){
  bool destructive=Removal(action)||glyph=="trash-2";
  string tint=destructive?Red:glyph=="triangle-alert"?Sun:Accent;
  var dialog=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Title=title,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Width=424,SizeToContent=SizeToContent.Height,
   FontFamily=Sans,UseLayoutRounding=true};
  var stack=new StackPanel();
  var card=Box(stack,20,Paper,15);
  dialog.Content=card;
  var header=Put(stack,new DockPanel());
  var badge=Box(Icon(glyph,19,tint),9,Raised,10);
  badge.Background=PromptTint(tint,.12);
  badge.BorderThickness=new Thickness(0);
  Put(header,badge,Dock.Left,12);
  Put(header,Btn("x","",()=>dialog.Close(),30,32,Clear,"Close"),Dock.Right);
  var heading=Put(header,Txt(title,17,true));
  if(destructive)heading.Foreground=B(Red);
  var body=Word(message,"DetailText",14);
  body.TextWrapping=TextWrapping.Wrap;body.TextTrimming=TextTrimming.None;body.LineHeight=21;
  var scroll=Put(stack,new ScrollViewer{Content=body,MaxHeight=Math.Min(300,SystemParameters.WorkArea.Height*.45),
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  scroll.Margin=new Thickness(0,14,0,2);
  Put(stack,Rule());
  var row=Put(stack,Row());row.HorizontalAlignment=HorizontalAlignment.Right;row.Margin=new Thickness(0,15,0,0);
  Button safe=null;
  if(cancel!=null)safe=Put(row,Btn("",cancel,()=>{if(alternative!=null)alternative();dialog.DialogResult=false;},Math.Max(82,28+cancel.Length*7),35,Raised),Dock.Left,8);
  var yes=Put(row,Btn(action=="OK"?"check":glyph,action,()=>dialog.DialogResult=true,Math.Max(96,56+action.Length*7),35,destructive?Raised:Accent));
  if(destructive){
   yes.Background=PromptTint(Red,.12);
   yes.BorderBrush=PromptTint(Red,.28);
  }
  dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
  dialog.Loaded+=(s,e)=>{(safe??yes).Focus();PickerZoom((FrameworkElement)dialog.Content,.965,165);};
  return dialog.ShowDialog()==true;
 }
}
