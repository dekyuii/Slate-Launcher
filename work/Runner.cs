using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

using System.IO;
class Runner {
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64000000};}
 public static string Exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
}
