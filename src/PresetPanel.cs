using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace KksCardManager
{
    internal sealed partial class PresetPanel : UserControl
    {
        readonly Func<string> game;
        readonly TextBox search=UiTheme.MakeTextBox(), title=UiTheme.MakeTextBox(),
            category=UiTheme.MakeTextBox(), desc=UiTheme.MakeTextBox(), filter=UiTheme.MakeTextBox();
        readonly ComboBox group=Choice("所有分类"), normal=Choice("自动兼容","完整 AX","保留原图");
        readonly CheckBox force=new CheckBox{Text="转换为 Az",Checked=true,Width=104},
            lights=new CheckBox{Text="角色灯光",Width=98}, hair=new CheckBox{Text="增强发丝",Width=100};
        readonly ListBox list=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
            DrawMode=DrawMode.OwnerDrawFixed, IntegralHeight=false,ItemHeight=62};
        readonly CheckedListBox actors=new CheckedListBox{CheckOnClick=true,IntegralHeight=false,
            Dock=DockStyle.Fill, BorderStyle=BorderStyle.FixedSingle};
        readonly TextBox status=new TextBox{Dock=DockStyle.Fill, Multiline=true,ReadOnly=true,
            ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=UiTheme.Surface2,ForeColor=UiTheme.Muted};
        readonly DataGridView grid=Grid(), files=Grid();
        readonly PictureBox picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=UiTheme.Surface2};
        readonly Label count=Caption("预设库"),kindLabel=Caption(""),info=Caption(""),preview=Caption("预览");
        readonly Panel editor=new Panel{Dock=DockStyle.Fill},resources=new Panel{Dock=DockStyle.Fill,Visible=false};
        readonly ToolTip tips=new ToolTip();
        readonly TableLayoutPanel layout=Table(3,1);
        List<Map> entries=new List<Map>(), visible=new List<Map>(), characters=new List<Map>();
        Map current, model;
        Button save,remove,parameters,links,rollbackLast;
        string lastRollbackId="";
        bool busy,loaded,loading,dirty;
        string Id {get{return current.Str("id");}}
        bool Locked {get{return Id.StartsWith("builtin:");}}

        static Label Caption(string text)
        {
            var l=UiTheme.MakeLabel(text,UiTheme.Text);
            l.AutoEllipsis=true;l.Dock=DockStyle.Fill;l.Font=new Font("Microsoft YaHei UI",9.5f,FontStyle.Bold);
            return l;
        }
        static ComboBox Choice(params string[] names)
        {
            var b=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.System};
            b.Items.AddRange(names);b.SelectedIndex=0;return b;
        }
        static DataGridView Grid()
        {
            var g=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                AllowUserToResizeRows=false,AutoGenerateColumns=false,MultiSelect=false,RowHeadersVisible=false,
                ColumnHeadersHeight=36,EnableHeadersVisualStyles=false,BorderStyle=BorderStyle.None,
                BackgroundColor=UiTheme.Surface,GridColor=Color.FromArgb(228,233,241),
                CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,
                SelectionMode=DataGridViewSelectionMode.FullRowSelect,EditMode=DataGridViewEditMode.EditOnKeystrokeOrF2};
            g.RowTemplate.Height=31;
            g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(234,240,248);
            g.ColumnHeadersDefaultCellStyle.ForeColor=UiTheme.Muted;
            g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(220,236,255);
            g.DefaultCellStyle.SelectionForeColor=Color.FromArgb(12,72,145);
            g.DefaultCellStyle.Padding=new Padding(3,0,0,0);
            return g;
        }
        static TableLayoutPanel Table(int columns,params int[] heights)
        {
            var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=columns,RowCount=heights.Length,
                Margin=Padding.Empty,BackColor=UiTheme.Surface};
            foreach(int h in heights)t.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
            return t;
        }
        static FlowLayoutPanel Bar(params Control[] controls)
        {
            var b=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty,AutoScroll=true};
            b.Controls.AddRange(controls);return b;
        }
        Button Btn(string label,Action action,int width=66,bool primary=false)
        {
            var b=UiTheme.MakeButton(label,primary);b.Size=new Size(width,31);
            b.Click+=delegate {if(!busy)action();};return b;
        }
        static Control Box(Control c)
        {
            c.Dock=DockStyle.Fill;c.Margin=new Padding(3,6,3,3);return c;
        }

        public bool IsBusy { get { return busy; } }

        public PresetPanel(Func<string> gameRoot)
        {
            game=gameRoot;AutoScaleMode=AutoScaleMode.Inherit;
            BackColor=UiTheme.Background;Padding=new Padding(12);MinimumSize=new Size(1190,720);
            layout.RowStyles[0]=new RowStyle(SizeType.Percent,100);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,236));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,256));
            layout.BackColor=BackColor;Controls.Add(layout);
            BuildLibrary();BuildEditor();BuildStudio();
            foreach(var b in new[]{title,category,desc}) b.TextChanged+=delegate {Changed();};
            hair.CheckedChanged+=delegate {Changed();};
            force.CheckedChanged+=delegate {if(resources.Visible && !loading) CheckFiles();};
            grid.CellValueChanged+=delegate {Changed();};
            grid.CurrentCellDirtyStateChanged+=delegate {
                if(grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.SelectionChanged+=delegate {if(!loading) PreviewRow();};
            grid.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){
                if(!Locked && e.ColumnIndex==4 && grid.CurrentRow!=null && IsPath(Cell(grid.CurrentRow,2))) Relink();
            };
        }
        void BuildLibrary()
        {
            var pane=Table(1,40,38,40,0,40,40);pane.Padding=new Padding(9);pane.Margin=new Padding(0,0,9,0);
            layout.Controls.Add(pane,0,0);
            pane.Controls.Add(count);
            var query=Table(2,37);query.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,45));query.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            query.Controls.Add(Caption("搜索"));query.Controls.Add(Box(search));pane.Controls.Add(query);pane.Controls.Add(Box(group));pane.Controls.Add(list);
            search.TextChanged+=delegate {if(!loading)FilterList(Id);};
            group.SelectedIndexChanged+=delegate {if(!loading)FilterList(Id);};
            picture.Paint+=DrawSummary;
            tips.SetToolTip(search,"按名称、说明、参数或备注搜索");
            list.DrawItem+=DrawEntry;list.SelectedIndexChanged+=SelectEntry;
            remove=Btn("删除",Delete,59);
            tips.SetToolTip(remove,"删除预设。内置预设删除后无法直接找回，可从仓库源代码获取。");
            pane.Controls.Add(Bar(Btn("新建",NewItem,60),Btn("复制",Duplicate,60),remove));
            pane.Controls.Add(Bar(Btn("导入",Import,60),Btn("导出",Export,60),Btn("刷新",delegate {if(CanLeave())Reload(Id);},59)));
        }
        void DrawEntry(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=visible.Count)return;
            var entry=visible[e.Index];var item=(Map)entry["item"];var box=e.Bounds;
            bool active=(e.State & DrawItemState.Selected)!=0;
            using(var fill=new SolidBrush(active?Color.FromArgb(228,239,255):Color.White))e.Graphics.FillRectangle(fill,box);
            if(active)using(var line=new SolidBrush(UiTheme.Accent))e.Graphics.FillRectangle(line,box.Left,box.Top,3,box.Height);
            var text=new Rectangle(box.X+10,box.Y+3,box.Width-14,box.Height/2);
            var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,item.Str("name"),Font,text,active?UiTheme.Accent:UiTheme.Text,flags);
            text.Y+=box.Height/2-5;
            var metadata=entry.Str("id").StartsWith("builtin:") ? "内置   /   "+item.Str("author") : "自定义   /   "+item.Str("category");
            TextRenderer.DrawText(e.Graphics,metadata+"   /   "+item.Rows("rows").Count()+" 项",Font,text,UiTheme.Muted,flags);
        }
        void BuildEditor()
        {
            var pane=Table(1,46,42,56,43,0,33);pane.Padding=new Padding(13,8,13,6);
            layout.Controls.Add(pane,1,0);
            var top=new Panel{Dock=DockStyle.Fill};
            save=Btn("保存预设",Save,104,true);save.Dock=DockStyle.Right;
            top.Controls.Add(kindLabel);top.Controls.Add(save);pane.Controls.Add(top);
            var meta=Table(4,40);
            foreach(var x in new[]{46,0,45,142})meta.ColumnStyles.Add(x==0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,x));
            meta.Controls.Add(Caption("名称"));meta.Controls.Add(Box(title));meta.Controls.Add(Caption("分类"));meta.Controls.Add(Box(category));
            desc.Multiline=true;desc.ScrollBars=ScrollBars.Vertical;
            pane.Controls.Add(meta);pane.Controls.Add(Box(desc));
            parameters=Btn("参数编辑",delegate {ShowFiles(false);},94);
            links=Btn("资源与绑定",delegate {ShowFiles(true);CheckFiles();},104);
            filter.Width=158;filter.Margin=new Padding(12,7,3,3);
            filter.TextChanged+=delegate {FilterRows();};
            tips.SetToolTip(filter,"在参数、值与备注中查找");
            pane.Controls.Add(Bar(parameters,links,Btn("常用参数",Quick,88),new Label{Text="筛选",AutoSize=true,Margin=new Padding(18,10,0,0)},filter));
            var content=new Panel{Dock=DockStyle.Fill};content.Controls.AddRange(new Control[]{editor,resources});
            pane.Controls.Add(content);pane.Controls.Add(info);
            info.ForeColor=UiTheme.Muted;info.Font=UiTheme.NormalFont;
            var tools=Bar(Btn("添加参数",AddRow,86),Btn("选择文件",Relink,86),Btn("移除行",Drop,78),
                Btn("绑定角色卡",delegate {Bind("card");},98),Btn("ZIPMOD",delegate {Bind("zipmod");},84),Btn("其他依赖",delegate {Bind("file");},86));
            tools.Dock=DockStyle.Bottom;tools.Height=49;
            grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="用",Width=42});
            foreach(string key in new[]{"区域","类型","参数名称","值","备注"})grid.Columns.Add(key,key);
            int[] widths={42,88,82,203,136,86};
            for(int i=0;i<widths.Length;i++){grid.Columns[i].Width=widths[i];grid.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;}
            grid.Columns[4].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;grid.Columns[4].MinimumWidth=110;
            editor.Controls.Add(grid);editor.Controls.Add(tools);
            foreach(string key in new[]{"状态","资源","作者","许可","来源","放置位置"})files.Columns.Add(key,key);
            files.ReadOnly=true;
            int[] fileWidths={56,130,140,132,150,0};
            for(int i=0;i<fileWidths.Length;i++)files.Columns[i].Width=fileWidths[i];
            files.Columns[5].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;files.Columns[5].MinimumWidth=130;
            files.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){
                if(e.RowIndex>=0 && e.ColumnIndex==4 && files.CurrentRow!=null)DownloadSelected();
            };
            var actions=Bar(Btn("重新检测",CheckFiles,82),Btn("修复路径",Repair,78),Btn("来源页",Visit,62),Btn("下载所选",DownloadSelected,78),Btn("载入角色卡",LoadCard,92),Btn("选择原包",Sources,82),Btn("生成衍生图",Prepare,90),Btn("资源指南",Help,80));
            actions.Dock=DockStyle.Bottom;actions.Height=49;
            resources.Controls.Add(files);resources.Controls.Add(actions);
            ShowFiles(false);
        }
        void DrawSummary(object sender,PaintEventArgs e)
        {
            if(picture.Image!=null || model==null)return;
            var g=e.Graphics;int w=picture.Width;
            string[] names={"skinGloss","wetRate","Glossiness","ShadowIntensity","DetailNormalMapScale2","NormalMapScale","SpecularPower"};
            string[] labels={"皮肤光泽","湿润度","身体光泽","阴影强度","二层细纹","法线强度","高光强度"};
            int y=8;
            int line=Font.Height+3;
            int step=Math.Max(line+10,picture.Height/6);
            for(int i=0;i<names.Length && y+line+6<picture.Height;i++){
                string key=names[i];
                var r=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(x=>Cell(x,3)==key && Cell(x,1)!="face" && Cell(x,1)!="Az/face" && Cell(x,1)!="Native/face" && Convert.ToBoolean(x.Cells[0].Value));
                float v;
                if(r==null || !float.TryParse(Cell(r,4),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))continue;
                TextRenderer.DrawText(g,labels[i],Font,new Point(9,y),UiTheme.Muted);
                TextRenderer.DrawText(g,Cell(r,4),Font,new Rectangle(0,y,w-11,line),UiTheme.Text,TextFormatFlags.Right);
                g.FillRectangle(Brushes.Gainsboro,12,y+line,w-24,4);
                using(var b=new SolidBrush(i<2?UiTheme.Accent2:UiTheme.Accent))
                    g.FillRectangle(b,12,y+line,(int)((w-24)*Math.Min(1f,Math.Max(0f,v))),4);
                y+=step;
            }
            if(y==8) TextRenderer.DrawText(g,"沿用基础材质流程",Font,picture.ClientRectangle,UiTheme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        void BuildStudio()
        {
            var pane=Table(1,35,0,41,39,106,41,34,34,42,41,82);pane.Padding=new Padding(10,7,10,9);
            pane.Margin=new Padding(9,0,0,0);layout.Controls.Add(pane,2,0);
            pane.Controls.Add(preview);pane.Controls.Add(picture);
            pane.Controls.Add(Bar(Btn("选择预览",delegate {Bind("preview");},100),Btn("截图目录",delegate {Workspace.Open("Shots");},100)));
            pane.Controls.Add(Bar(Btn("刷新角色",RefreshActors,102),Btn("ReShade 截图",Shot,111)));
            pane.Controls.Add(actors);pane.Controls.Add(Bar(Btn("读取为新预设",ReadActor,124),Btn("还原发丝",Restore,90)));
            pane.Controls.Add(Bar(force,lights));normal.Width=108;pane.Controls.Add(Bar(hair,normal));
            var start=Btn("预检、备份并应用",Apply,215,true);start.Dock=DockStyle.Fill;pane.Controls.Add(start);
            rollbackLast=Btn("回滚本次应用",RollbackLast,112);rollbackLast.Enabled=false;
            pane.Controls.Add(Bar(rollbackLast,Btn("使用说明",Help,102)));
            pane.Controls.Add(status);
            status.Text="先在卡片页设置游戏目录，再刷新 Studio 角色。";
        }
    }
}
