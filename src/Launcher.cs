using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
class Launcher {
 [STAThread] static void Main(string[] args){
  Assembly app=null;
  string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PullOverlay","current.pack");
  bool test=args.Length==1 && args[0]=="--test";
  string source="built-in";
  if(File.Exists(file)){
   try{
    byte[] data=ProtectedData.Unprotect(File.ReadAllBytes(file),System.Text.Encoding.UTF8.GetBytes("PullOverlay.LocalUpdate.v1"),DataProtectionScope.CurrentUser);
    var next=Assembly.Load(data);
    if(next.EntryPoint==null||next.GetType("Pull")==null)throw new InvalidDataException();
    app=next;source="updated";
   }catch{
    if(!test)MessageBox.Show("The local update could not be opened. Starting the built-in version.","Pull");
   }
  }
  if(app==null){
   using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream("base.exe"))
   using(var reader=new BinaryReader(stream))app=Assembly.Load(reader.ReadBytes((int)stream.Length));
  }
  app.EntryPoint.Invoke(null,new object[]{args});
  if(test)File.WriteAllText("work/launch-result.txt",source);
 }
}
