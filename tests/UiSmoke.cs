using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Reflection;
using KksCardManager;

class UiSmoke
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,int flags);
    static T Field<T>(object o,string n){return (T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);}
    static void Shot(Form f,string n)
    {
        f.Refresh();
        using(var img=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
            using(var g=Graphics.FromImage(img)){
                var dc=g.GetHdc();PrintWindow(f.Handle,dc,1);g.ReleaseHdc(dc);
            }
            img.Save(Path.Combine(Workspace.Data,n+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static async Task Wait(PresetPanel p)
    {
        for(int i=0;i<200 && Field<bool>(p,"busy");i++)await Task.Delay(100);
        if(Field<bool>(p,"busy"))throw new Exception("Timeout");
        await Task.Delay(200);
    }
    [STAThread] static int Main()
    {
        Application.EnableVisualStyles();
        Directory.CreateDirectory(Workspace.Data);
        var f=new MainForm();
        int code=1;
        f.Shown+=async delegate{
            try{
                f.ClientSize=new Size(1320,827);
                await Task.Delay(300);
                Shot(f,"ui-import");
                if(f.Controls.Find("Nav4",true).Length!=1 || f.Controls.Find("Nav5",true).Length!=1)
                    throw new Exception("history or diagnostics navigation missing");
                ((Button)f.Controls.Find("Nav1",true)[0]).PerformClick();
                var p=Field<PresetPanel>(f,"presets");
                await Wait(p);
                if(Field<Button>(p,"rollbackLast").Enabled)throw new Exception("rollback starts enabled");
                Shot(f,"ui-library");
                Field<Button>(p,"links").PerformClick();
                await Wait(p);
                if(Field<DataGridView>(p,"files").ColumnCount!=6)throw new Exception("resource attribution columns missing");
                Shot(f,"ui-resources");
                Field<Button>(p,"parameters").PerformClick();
                var l=Field<ListBox>(p,"list");
                if(l.Items.Count!=1)throw new Exception("catalog");
                if(l.Items[0].ToString()!="柔光瓷肌" || !Field<Label>(p,"kindLabel").Text.Contains("预设作者：Ch1Ku"))
                    throw new Exception("missing preset credit");
                if(!Field<Button>(p,"remove").Enabled || Field<Button>(p,"save").Enabled)
                    throw new Exception("builtin delete permission");
                Field<TextBox>(p,"search").Text="Ch1Ku";
                if(l.Items.Count!=1)throw new Exception("filter");
                f.ClientSize=new Size(930,620);await Task.Delay(250);
                Shot(f,"small");
                f.ClientSize=new Size(1360,850);
                typeof(PresetPanel).GetMethod("Duplicate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,null);
                await Wait(p);
                if(l.Items.Count!=2)throw new Exception("duplicate");
                if(!Field<Label>(p,"kindLabel").Text.Contains("原预设作者：Ch1Ku"))throw new Exception("copy credit");
                var grid=Field<DataGridView>(p,"grid");
                grid.Rows[0].Cells[5].Value="QA";
                Field<Button>(p,"save").PerformClick(); await Wait(p);
                if((string)grid.Rows[0].Cells[5].Value!="QA")throw new Exception("edit");
                Console.WriteLine("UI_OK");
                code=0;
            } catch(Exception ex){Console.WriteLine(ex);}
            Environment.Exit(code);
        };
        Application.Run(f);return code;
    }
}
