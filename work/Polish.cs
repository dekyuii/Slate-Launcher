using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
partial class Slate {
 void AskPanel(string title,string value,Action<string> answer,string acceptLabel="Create",Func<string,string> validate=null){
 var stack=new StackPanel();var head=Put(stack,new DockPanel());Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close dialog"),Dock.Right);
 Put(head,Txt(title,16,true));var input=new TextBox{Text=value,Foreground=B(Ink),Background=Brushes.Transparent,Padding=new Thickness(0),CaretBrush=B(Ink),BorderThickness=new Thickness(0),FontSize=14};
 TextMenu(input);var box=Put(stack,Box(input,10,Night,8));box.BorderBrush=B("FocusLine");box.Margin=new Thickness(0,14,0,18);
 var error=Put(stack,Word("",Red,12));error.Visibility=Visibility.Collapsed;error.TextWrapping=TextWrapping.Wrap;error.Margin=new Thickness(0,-8,0,12);
 var row=Put(stack,Row());row.HorizontalAlignment=HorizontalAlignment.Right;
 Action accept=()=>{string v=input.Text.Trim();if(v=="")return;if(validate!=null){string issue=validate(v);if(issue!=null){error.Visibility=Visibility.Visible;error.Text=issue;return;}}CloseLayer();answer(v);};
 Put(row,Btn("","Cancel",CloseLayer,80,34),Dock.Left,8);Put(row,Btn(acceptLabel=="Create"?"plus":"check",acceptLabel,accept,108,34,Accent));
 input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){accept();e.Handled=true;}};
 Layer(stack,404);input.SelectAll();input.Focus();
 }
 void Snapshot(string name){
 surface.UpdateLayout();var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(surface);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(name+".png"))enc.Save(f);
 }
}
