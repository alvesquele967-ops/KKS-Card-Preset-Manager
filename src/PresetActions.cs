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
    internal sealed partial class PresetPanel
    {
        void Message(string s)
        {
            status.Text=s.Replace("\r\n","\n").Replace("\n",Environment.NewLine);
            status.SelectionStart=0;status.ScrollToCaret();
        }
        bool Ask(string s)
        {
            return MessageBox.Show(this,s,"KKS Card & Preset Manager",MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;
        }
        public bool CanLeave()
        {
            return !busy && (!dirty || Ask("尚有未保存的预设更改。放弃这些更改？"));
        }
        void Changed()
        {
            if(loading || Locked || model==null)return;
            dirty=true;picture.Invalidate();kindLabel.Text="自定义   /   "+model.Str("mode")+"     •   未保存";
        }
        async Task<Map> Run(object request,string text)
        {
            if(busy)return null;
            busy=true;layout.Enabled=false;UseWaitCursor=true;Message(text);
            try {
                var result=await Engine.Run(request,game());
                Message(result.Str("message").Length>0?result.Str("message"):"操作完成");
                return result;
            } catch(Exception ex) {
                Message(ex.Message);
                MessageBox.Show(this,ex.Message,"操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return null;
            } finally { busy=false;layout.Enabled=true;UseWaitCursor=false; }
        }
        public void OpenLibrary(){if(!loaded && !busy)Reload("");}
        async void Reload(string id,string result="")
        {
            var all=await Run(new{op="catalog"},"正在读取预设库…");
            if(all==null)return;
            loaded=true;entries=all.Rows("entries").ToList();
            loading=true;search.Clear();group.Items.Clear();group.Items.Add("所有分类");
            foreach(string g in entries.Select(x=>((Map)x["item"]).Str("category")).Distinct()) group.Items.Add(g);
            group.SelectedIndex=0;loading=false;dirty=false;
            FilterList(id);
            Message(result.Length>0?result:all.Str("message").Length>0?all.Str("message"):"已加载 "+entries.Count+" 套预设。内置预设可复制后编辑或删除。");
        }
        void FilterList(string id)
        {
            var items=entries.Where(x=>(group.SelectedIndex<=0 || ((Map)x["item"]).Str("category")==group.Text)
                && Engine.Json(x["item"]).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToList();
            if(dirty && current!=null && !items.Contains(current))items.Insert(0,current);
            loading=true;visible=items;list.BeginUpdate();list.Items.Clear();
            foreach(var e in visible)list.Items.Add(((Map)e["item"]).Str("name"));
            list.EndUpdate();count.Text="预设库    "+items.Count+" / "+entries.Count;
            int i=visible.FindIndex(x=>x.Str("id")==id);loading=false;
            if(items.Count>0)list.SelectedIndex=Math.Max(i,0);
            else info.Text="无匹配结果，右侧保留上次选择";
        }
        void SelectEntry(object sender,EventArgs args)
        {
            if(loading || list.SelectedIndex<0)return;
            Map selected=visible[list.SelectedIndex];
            if(selected==current && dirty)return;
            if(!CanLeave()){
                loading=true;list.SelectedIndex=visible.IndexOf(current);loading=false;return;
            }
            loading=true;current=selected;model=Engine.Parse(Engine.Json(current["item"]));
            bool az=model.Str("mode")=="Az";
            title.Text=model.Str("name");category.Text=model.Str("category");desc.Text=model.Str("description");
            title.ReadOnly=desc.ReadOnly=category.ReadOnly=grid.ReadOnly=Locked;
            remove.Enabled=model!=null;save.Enabled=!Locked;hair.Enabled=az && !Locked;
            hair.Checked=model.Str("hair_gloss")=="True";force.Enabled=lights.Enabled=normal.Enabled=az;
            kindLabel.Text=(Locked?"内置   /   只读 · 可删除":"自定义")+"     ·     "+(az?"Az 材质":"Studio 快照");
            if(model.Str("author").Length>0)
                kindLabel.Text+="     ·     预设作者："+model.Str("author");
            else if(model.Str("sourceAuthor").Length>0)
                kindLabel.Text+="     ·     原预设作者："+model.Str("sourceAuthor");
            grid.Rows.Clear();filter.Clear();
            foreach(var r in model.Rows("rows"))Insert(r);
            loading=false;dirty=false;
            ShowFiles(false);FilterRows();PreviewRow();
        }
        static string Cell(DataGridViewRow r,int i){return Convert.ToString(r.Cells[i].Value);}
        static bool IsPath(string k){return new[]{"textures","preview","file","card","zipmod"}.Contains(k);}
        void Insert(Map r)
        {
            var index=grid.Rows.Add(r["on"],r.Str("part"),r.Str("kind"),r.Str("key"),r.Str("value"),r.Str("note"));
            grid.Rows[index].Tag=r;
        }
        Map Snapshot()
        {
            grid.EndEdit();var rows=new List<Map>();
            foreach(DataGridViewRow r in grid.Rows){
                var m=new Map((Map)r.Tag);m["on"]=Convert.ToBoolean(r.Cells[0].Value);
                m["part"]=Cell(r,1);m["kind"]=Cell(r,2);m["key"]=Cell(r,3);m["value"]=Cell(r,4);m["note"]=Cell(r,5);
                rows.Add(m);
            }
            var value=new Map(model);
            value["name"]=title.Text.Trim();value["category"]=category.Text.Trim();value["description"]=desc.Text;
            value["rows"]=rows;value["hair_gloss"]=hair.Checked;
            return value;
        }
        void FilterRows()
        {
            grid.EndEdit();grid.CurrentCell=null;
            int n=0;string text=filter.Text.Trim();
            foreach(DataGridViewRow r in grid.Rows){
                r.Visible=text.Length==0 || (text=="#常用"?new[]{"Glossiness","DetailNormalMapScale2","DetailNormalMapScale","IndirectSpecularIntensity","SpecularPower","skinGloss","wetRate","DummyAmbient","BaseColor","ShadowIntensity"}.Contains(Cell(r,3)):
                    Enumerable.Range(1,5).Any(i=>Cell(r,i).IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0));
                if(r.Visible)n++;
            }
            info.Text=n+" / "+grid.Rows.Count+" 项    ·    "+(Locked?"内置预设可复制后编辑，也可删除":"双击编辑，复选框控制是否写入");
        }
        void Quick(){ShowFiles(false);filter.Text=filter.Text=="#常用"?"":"#常用";}
        bool Editable()
        {
            if(!Locked && model!=null)return true;
            Message("请先复制内置预设，再修改参数或绑定文件。");return false;
        }
        void AddRow()
        {
            if(!Editable())return;
            filter.Clear();
            Insert(new Map{{"on",true},{"part",model.Str("mode")=="Az"?"Az/body":"body"},{"kind","floats"},{"key",""},{"value","0"},{"note",""}});
            grid.CurrentCell=grid.Rows[grid.Rows.Count-1].Cells[3];grid.BeginEdit(true);Changed();
        }
        void Drop()
        {
            if(!Editable() || grid.CurrentRow==null)return;
            grid.Rows.Remove(grid.CurrentRow);Changed();FilterRows();
        }
        async void Persist(Map item,bool create)
        {
            var result=await Run(new{op="save",item,id=create?"":Id,revision=current.Str("revision")},"正在保存…");
            if(result!=null)Reload(result.Str("id"),"预设已保存");
        }
        void NewItem()
        {
            if(!CanLeave())return;
            var item=Engine.Parse(@"{""name"":""新建材质预设"",""category"":""自定义"",""schema"":2,""mode"":""Az"",""rows"":[]}");
            Persist(item,true);
        }
        void Save(){if(Editable())Persist(Snapshot(),false);}
        void Duplicate()
        {
            if(model==null)return;
            var item=Snapshot();
            item["name"]=title.Text+" · 副本";
            if(item.Str("author").Length>0) {
                item["sourceAuthor"]=item["author"];
                item.Remove("author");
            }
            Persist(item,true);
        }
        async void Delete()
        {
            if(model==null)return;
            if(Locked) {
                if(!Ask("删除内置预设 “"+title.Text+"”？\n\n删除后无法直接找回，也不能撤销。\n如需恢复，可从 GitHub 仓库源代码的 engine/builtin.json 取得该预设，再通过“导入”加入。\n\n确定删除？"))return;
            } else if(!Ask("将 “"+title.Text+"” 移入 History？"))return;
            var r=await Run(new{op="delete",id=Id,revision=current.Str("revision")},"正在删除…");
            if(r!=null)Reload("",r.Str("message"));
        }
        async void Import()
        {
            if(!CanLeave())return;
            using(var dlg=new OpenFileDialog{Filter="预设或旧版整库|*.json"}){
                if(dlg.ShowDialog()!=DialogResult.OK)return;
                var r=await Run(new{op="import",path=dlg.FileName},"正在校验并导入…");
                if(r!=null)Reload(r.Str("id"),r.Str("message"));
            }
        }
        async void Export()
        {
            if(model==null)return;
            using(var dlg=new SaveFileDialog{Filter="预设配置|*.json",FileName="Preset.json"}){
                if(dlg.ShowDialog()==DialogResult.OK){
                    var result=await Run(new{op="export",item=Snapshot(),path=dlg.FileName},"正在导出并生成 credits 清单…");
                    if(result!=null)MessageBox.Show(this,result.Str("message"),"导出完成",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
            }
        }
        async void Bind(string kind,DataGridViewRow replace=null)
        {
            if(!Editable())return;
            using(var dlg=new OpenFileDialog{Filter=kind=="zipmod"?"Zipmod|*.zipmod":kind=="file"?"资源|*.*":"PNG|*.png"}){
                if(dlg.ShowDialog()!=DialogResult.OK)return;
                if(kind=="card" && !PngCardInspector.Inspect(dlg.FileName).IsCharacterCard) {Message("未检测到有效的角色卡签名");return;}
                var r=await Run(new{op="bind",kind,path=dlg.FileName},"正在检查文件…");
                if(r==null)return;
                filter.Clear();
                if(kind=="preview" && replace==null)replace=grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(x=>Cell(x,2)=="preview");
                if(replace==null)Insert(r);
                else {
                    if(kind=="zipmod" && Cell(replace,3)!=r.Str("key") && !Ask("GUID 不同，替换依赖？"))return;
                    if(kind=="zipmod")replace.Cells[3].Value=r.Str("key");
                    replace.Cells[4].Value=r.Str("value");
                    if(kind=="card" || kind=="zipmod")replace.Tag=r;
                    if(kind=="zipmod" && Cell(replace,5).StartsWith("版本 "))replace.Cells[5].Value=r.Str("note");
                }
                Changed();ShowFiles(false);PreviewRow();
            }
        }
        void Relink()
        {
            var r=grid.CurrentRow;
            if(r==null || !IsPath(Cell(r,2))){Message("请选择贴图、角色卡、预览或依赖行。");return;}
            Bind(Cell(r,2),r);
        }
        void ShowFiles(bool show)
        {
            resources.Visible=show;editor.Visible=!show;
            links.BackColor=show?UiTheme.Accent:UiTheme.Surface2;parameters.BackColor=show?UiTheme.Surface2:UiTheme.Accent;
            links.ForeColor=show?Color.White:UiTheme.Text;parameters.ForeColor=show?UiTheme.Text:Color.White;
        }
        async void CheckFiles()
        {
            if(model==null)return;
            files.Rows.Clear();
            var r=await Run(new{op="resources",item=Snapshot(),force=force.Checked},"正在检测安装位置与来源…");
            if(r==null)return;
            int bad=0,unknown=0;
            foreach(var f in r.Rows("files")){
                var x=files.Rows[files.Rows.Add(f.Str("status"),f.Str("key"),f.Str("author"),
                    f.Str("license"),f.Str("source"),f.Str("value"))];x.Tag=f;
                x.Cells[5].ToolTipText=f.Str("path");
                string link=f.Str("url");
                if(f.Str("download").Length>0)link+=(link.Length>0?"\n":"")+"可直接下载："+f.Str("download");
                if(link.Length>0)x.Cells[4].ToolTipText=link;
                if(f.Str("known")!="True"){
                    unknown++;
                    x.Cells[2].Style.ForeColor=UiTheme.Warning;
                    x.Cells[3].Style.ForeColor=UiTheme.Warning;
                    x.Cells[4].Style.ForeColor=UiTheme.Warning;
                    x.Cells[2].ToolTipText="来源、作者或许可未登记，导出 credits 时会标记";
                }
                bool ok=f.Str("status")=="就绪";if(!ok)bad++;
                x.Cells[0].Style.ForeColor=ok?UiTheme.Accent2:UiTheme.Warning;
            }
            info.Text=files.Rows.Count+" 项依赖   /   "+bad+" 项需处理   /   "+unknown+" 项来源未登记     ·    悬停可查看路径与来源链接";
            Message(info.Text);
        }
        void Repair()
        {
            if(files.CurrentRow==null)return;
            string path=((Map)files.CurrentRow.Tag).Str("value");
            foreach(DataGridViewRow row in grid.Rows)if(Cell(row,4)==path && Editable()){Bind(Cell(row,2),row);return;}
            Message("按资源指南把此依赖安装到指定位置，再点击重新检测。");
            Workspace.Open("Assets");
        }
        void Visit()
        {
            if(files.CurrentRow==null)return;
            Uri uri;
            if(Uri.TryCreate(((Map)files.CurrentRow.Tag).Str("url"),UriKind.Absolute,out uri) && uri.Scheme=="https")Process.Start(uri.AbsoluteUri);
            else Help();
        }
        async void DownloadSelected()
        {
            if(files.CurrentRow==null){Message("请先选择一行资源。");return;}
            var f=(Map)files.CurrentRow.Tag;
            if(f.Str("download").Length>0){
                var r=await Run(new{op="download",item=Snapshot(),value=f.Str("value")},"正在下载公开原图…");
                if(r!=null){MessageBox.Show(this,r.Str("message"),"下载资源",MessageBoxButtons.OK,MessageBoxIcon.Information);CheckFiles();}
                return;
            }
            if(f.Str("url").Length>0){Visit();return;}
            if(f.Str("known")=="True"){
                MessageBox.Show(this,"该资源已安装在本地或由本机生成，无需下载。需要重建衍生图时点击“生成衍生图”。",
                    "资源来源",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            MessageBox.Show(this,"该资源来源与许可未登记，无法提供可靠下载链接。请按来源页或作者说明核对。",
                "来源未登记",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        async void Sources()
        {
            using(var dlg=new OpenFileDialog{Multiselect=true,Filter="AX 或 SkinEffects 本地原包|*.zip;*.bin;*.png"}){
                if(dlg.ShowDialog()!=DialogResult.OK)return;
                var result=await Run(new{op="sources",paths=dlg.FileNames},"正在识别本地素材…");
                if(result!=null){MessageBox.Show(this,result.Str("message"));CheckFiles();}
            }
        }
        async void Prepare()
        {
            var r=await Run(new{op="prepare"},"正在从本地原图生成…");
            if(r!=null){MessageBox.Show(this,r.Str("message"));CheckFiles();}
        }
        void Help()
        {
            string path=Path.Combine(Workspace.Root,"README.md");
            if(File.Exists(path))Process.Start("notepad.exe","\""+path+"\"");
            else Message("请查看发行包中的 README.md");
        }
        void PreviewRow()
        {
            var selected=grid.CurrentRow;
            var rows=grid.Rows.Cast<DataGridViewRow>();
            if(selected==null || !new[]{"preview","card","textures"}.Contains(Cell(selected,2)))
                selected=rows.FirstOrDefault(r=>Cell(r,2)=="preview")??rows.FirstOrDefault(r=>Cell(r,2)=="card");
            if(picture.Image!=null){picture.Image.Dispose();picture.Image=null;}
            preview.Text="参数预览";picture.Invalidate();
            if(selected==null)return;
            string path=Cell(selected,4);
            try {
                if(path.Contains("..") || path.Contains(":") || path.Contains("\\") || path.Contains("//"))return;
                if(path.StartsWith("Local/")){
                    var m=Engine.Parse(File.ReadAllText(Path.Combine(Workspace.Data,"paths.json")));path=m.Str(path);
                } else if(path.StartsWith("Game/"))path=Path.Combine(game(),path.Substring(5));
                else if(path.StartsWith("Assets/") && !path.Contains(".."))path=Path.Combine(Workspace.Data,path);
                else return;
                using(var img=Image.FromFile(path))picture.Image=new Bitmap(img);
                preview.Text=Cell(selected,3);
            } catch {preview.Text="预览    /    文件不可用";}
        }
        async void LoadCard()
        {
            if(files.CurrentRow==null)return;
            var path=((Map)files.CurrentRow.Tag).Str("value");
            var card=Snapshot().Rows("rows").FirstOrDefault(r=>r.Str("kind")=="card" && r.Str("value")==path);
            if(card==null){Message("请先选择绑定的角色卡行。");return;}
            var answer=MessageBox.Show(this,"备份后载入角色卡。请选择角色类型。\n是 = 女，否 = 男。","载入角色卡",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
            if(answer==DialogResult.Cancel)return;
            var r2=await Run(new{op="loadCard",card,sex=answer==DialogResult.Yes?"female":"male"},"正在备份并加载…");
            if(r2!=null){ClearRollback();RefreshActors();}
        }
        async void RefreshActors()
        {
            actors.Items.Clear();
            var r=await Run(new{op="characters"},"连接本机 KKMCP…");
            if(r==null)return;
            characters=r.Rows("actors").ToList();
            foreach(var a in characters)actors.Items.Add("["+a.Str("id")+"]  "+a.Str("name"));
            Message("Studio 在线   /   "+characters.Count+" 名角色");
        }
        int[] Targets()
        {
            return actors.CheckedIndices.Cast<int>().Select(i=>Convert.ToInt32(characters[i]["id"])).ToArray();
        }
        async void ReadActor()
        {
            var ids=Targets();
            if(ids.Length!=1){Message("请只勾选一名来源角色。");return;}
            if(!CanLeave())return;
            var r=await Run(new{op="capture",ids,actor=characters[actors.CheckedIndices[0]]},"正在读取实时材质与插件…");
            if(r!=null)Reload(r.Str("id"),r.Str("message"));
        }
        async void Apply()
        {
            var ids=Targets();
            if(ids.Length==0 || model==null){Message("请刷新并勾选目标角色。");return;}
            var names=actors.CheckedIndices.Cast<int>().Select(i=>characters[i].Str("name")).ToArray();
            var item=Snapshot();
            var pre=await Run(new{op="preflight",ids,names,item,force=force.Checked,lights=lights.Checked,
                normal=new[]{"auto","ax","source"}[normal.SelectedIndex]},"正在执行应用前检查…");
            if(pre==null)return;
            if(pre.Str("ok")!="True"){
                MessageBox.Show(this,pre.Str("message"),"应用前检查未通过",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return;
            }
            if(!Ask(pre.Str("message")+"\n\n继续备份场景并应用？"))return;
            var result=await Run(new{op="apply",ids,names,item,force=force.Checked,lights=lights.Checked,
                normal=new[]{"auto","ax","source"}[normal.SelectedIndex]},"正在备份并应用，请勿切换场景…");
            if(result==null)return;
            string backupId=result.Str("backupId");
            if(backupId.Length>0){lastRollbackId=backupId;rollbackLast.Enabled=true;}
            if(result.Str("failed")=="True")MessageBox.Show(this,"存在未完成项，请查看数据目录中的 LastApply.txt。","应用结果",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        async void RollbackLast()
        {
            if(lastRollbackId.Length==0){Message("当前会话没有可回滚的应用，请在“历史与回收站”选择场景备份。");return;}
            if(!Ask("回滚到最近一次应用前的场景？\n\n当前场景会先创建新的安全备份，再载入历史场景。"))return;
            var result=await Run(new{op="rollback",id=lastRollbackId},"正在备份当前场景并回滚…");
            if(result==null)return;
            ClearRollback();
            RefreshActors();
        }
        void ClearRollback()
        {
            lastRollbackId="";
            if(rollbackLast!=null)rollbackLast.Enabled=false;
        }
        public void RefreshAfterHistory(bool libraryChanged,bool sceneRestored)
        {
            if(sceneRestored){ClearRollback();RefreshActors();}
            if(libraryChanged && loaded){
                if(dirty && !Ask("预设库已变化。放弃当前未保存的修改并刷新？"))return;
                Reload(Id);
            }
        }
        async void Restore()
        {
            var ids=Targets();if(ids.Length==0){Message("请勾选角色。");return;}
            var result=await Run(new{op="restore",ids},"正在备份并还原发丝…");
            if(result!=null)ClearRollback();
        }
        async void Shot()
        {
            var r=await Run(new{op="shot"},"正在读取 ReShade 帧…");
            if(r!=null){
                if(picture.Image!=null)picture.Image.Dispose();
                using(var img=Image.FromFile(r.Str("path")))picture.Image=new Bitmap(img);
                preview.Text="ReShade 截图";
            }
        }
    }
}
