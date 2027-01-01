using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
internal sealed partial class Studio {
    sealed class Patch {
        internal Mix mix;internal int net,slot;internal float amount,trim;internal bool matched;
        internal Patch(Studio s){mix=s.mix.Copy();net=s.network;slot=s.slot;amount=s.expression;trim=s.levelTrim;matched=s.match;}
        internal bool IsCurrent(Studio s){
            return slot==s.slot&&net==s.network&&matched==s.match&&amount==s.expression&&trim==s.levelTrim&&Same(mix,s.mix);
        }
    }
    readonly List<Patch> back=new List<Patch>(),forward=new List<Patch>();
    Patch lastEdit;
    int focusItem=-1,lastEditGroup=-1;
    long lastEditTime;
    void ResetHistory(){back.Clear();forward.Clear();lastEdit=new Patch(this);lastEditGroup=-1;}
    int editedKey=-1;
    void RecordHistory(){
        int key=drag!=null?drag.key:editedKey;editedKey=-1;
        if(lastEdit==null||lastEdit.IsCurrent(this))return;
        long t=elapsed.ElapsedMilliseconds;
        if(key<0||key!=lastEditGroup||(drag==null&&t-lastEditTime>480)){
            back.Add(lastEdit);if(back.Count>64)back.RemoveAt(0);
        }
        lastEditTime=t;lastEditGroup=key;
        forward.Clear();lastEdit=new Patch(this);
    }
    void RestoreEdit(bool redo){
        FlushParam();
        var from=redo?forward:back;var to=redo?back:forward;
        if(from.Count==0){Say(redo?"没有可重做的操作":"没有可撤销的操作",1150);return;}
        to.Add(new Patch(this));var v=from[from.Count-1];from.RemoveAt(from.Count-1);
        if(slot!=v.slot)Remember(slot);
        slot=v.slot;network=v.net;expression=v.amount;levelTrim=v.trim;match=v.matched;
        float power=mix.p[0];mix=v.mix.Copy();mix.p[0]=power;bank=Bank();
        lastEdit=new Patch(this);lastEditGroup=-1;Send();Say(redo?"已重做":"已撤销",1050);
    }
    void FocusMark(){
        if(focusItem<0||focusItem>=items.Count)return;
        var rect=items[focusItem].r;
        using(var path=Rect(rect.X+1,rect.Y+1,rect.Width-2,rect.Height-2,9))
        using(var pen=new Pen(Green,2.1f))g.DrawPath(pen,path);
    }
    bool ProKey(Keys key,bool repeat){
        if(key==(Keys.Control|Keys.M)||key==(Keys.Control|Keys.Z)||key==(Keys.Control|Keys.Y)||key==Keys.F4){
            if(!repeat)Safe(delegate{
                if(key==Keys.F4)NativeEditor();
                else if(key==(Keys.Control|Keys.M))CompactMode();
                else RestoreEdit(key==(Keys.Control|Keys.Y));
            });
            return true;
        }
        if(items.Count==0)return false;
        if(key==Keys.Tab||key==(Keys.Shift|Keys.Tab)){
            focusItem=(focusItem<0?(key==Keys.Tab?0:items.Count-1):(focusItem+items.Count+(key==Keys.Tab?1:-1))%items.Count);
            tip="";Invalidate();return true;
        }
        if(focusItem<0||focusItem>=items.Count)return false;
        Hit h=items[focusItem];int k=h.key;
        if(key==Keys.Enter){
            if(!repeat&&h.a!=null)Safe(h.a);return true;
        }
        if(k<0||k==Orbit)return false;
        Keys arrow=key&Keys.KeyCode;
        int step=arrow==Keys.Up||arrow==Keys.Right?1:arrow==Keys.Down||arrow==Keys.Left?-1:0;
        if(step==0)return false;
        Safe(delegate{Apply(k,Value(k)+step*((key&Keys.Shift)!=0?.2f:1)*(k==Channel?.5f:High(k)-Low(k)>5?.1f:.01f));});return true;
    }
    static ComboBox NativeChoice(string name,string[] names,int selectedIndex){
        ComboBox c=new ComboBox{AccessibleName=name,DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        c.Items.AddRange(names);c.SelectedIndex=selectedIndex;return c;
    }
    // A real Windows control tree for assistive software and exact numeric entry.
    Form ControlPanel(){
        var form=new Form{Text="星稔 Live+ Pro G4    ·    数值调音",StartPosition=FormStartPosition.CenterParent,
            AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),Font=new Font("Microsoft YaHei UI",10),
            MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,Size=new Size(562,628),MinimumSize=new Size(402,336)};
        var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(16,14,18,14),AutoScroll=true};
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,49));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,51));
        int row=0;
        Action<string,Control> add=delegate(string name,Control ctrl){
            table.RowCount=row+1;table.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            table.Controls.Add(new Label{Text=name,TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill},0,row);
            ctrl.TabIndex=row;ctrl.AccessibleName=name;table.Controls.Add(ctrl,1,row++);
        };
        var power=new Button{Dock=DockStyle.Fill};
        var slotsList=NativeChoice("对比",new[]{"A","B"},slot);
        var models=NativeChoice("模型",modelNames,network);
        models.AccessibleDescription="第三代为默认网络，第四代为实验模型。动态读数均为声学代理。";
        var scenes=NativeChoice("声场",Mix.Layouts,mix.layout);
        var presets=NativeChoice("预设",Mix.Banks,bank>=6?-1:bank);
        var automatic=new CheckBox{Checked=match,Dock=DockStyle.Fill,Text="跟随原声"};
        var fast=new CheckBox{Checked=mix.p[14]>0,Dock=DockStyle.Fill,Text="启用"};
        var reduce=new CheckBox{Checked=!motion,Dock=DockStyle.Fill,Text="减少动效"};
        add("效果开关",power);add("对比槽",slotsList);add("声音预设",presets);add("虚拟布局",scenes);add("神经网络",models);
        add("响度匹配",automatic);add("快速动态",fast);add("显示",reduce);
        int[] ids={1,2,3,4,5,6,8,9,10,11,12,13,16,Emotion,17,18,19,Headroom};
        string[] names={"鼓点力度","低频下潜","乐器厚度","人声前移","瞬态轮廓","齿音抑制","空间发送","左右宽度","顶部层","侧后层","中央聚焦","输出微调","网络力度","情绪力度","密度保护","空间避让","左右平衡","输出余量"};
        var list=new List<NumericUpDown>();bool sync=false;
        Action refresh=delegate{
            sync=true;try{
                presets.SelectedIndex=bank>=6?-1:bank;models.SelectedIndex=network;scenes.SelectedIndex=mix.layout;
                power.Text=bus==null?"未连接":mix.p[0]>0?"已开启，按下旁路":"已旁路，按下开启";power.Enabled=bus!=null;
                power.AccessibleName=power.Text;automatic.Checked=match;fast.Checked=mix.p[14]>0;
                for(int i=0;i<list.Count;i++){
                    int k=ids[i],scale=(int)list[i].Tag;
                    list[i].Value=Math.Min(list[i].Maximum,Math.Max(list[i].Minimum,(decimal)Value(k)*scale));
                    list[i].Enabled=k==13?!match:k==Headroom?match:k==Emotion?network>=2:k!=16||network>0;
                }
            }finally{sync=false;}
        };
        for(int i=0;i<ids.Length;i++){
            int k=ids[i];int scale=High(k)-Low(k)>5?1:100;
            var c=new NumericUpDown{Dock=DockStyle.Fill,Minimum=(decimal)Low(k)*scale,Maximum=(decimal)High(k)*scale,
                Increment=scale==1?.1M:1M,DecimalPlaces=2,Tag=scale};
            list.Add(c);add(names[i]+(scale==1?" (dB)":" (%)"),c);
            c.ValueChanged+=delegate{if(!sync){Safe(delegate{Apply(k,(float)c.Value/scale);});sync=true;presets.SelectedIndex=bank>=6?-1:bank;sync=false;}};
        }
        power.Click+=delegate{Safe(Switch);refresh();};
        models.SelectionChangeCommitted+=delegate{SelectNetwork(models.SelectedIndex);refresh();};
        scenes.SelectionChangeCommitted+=delegate{mix.Select(scenes.SelectedIndex);bank=Bank();Send();refresh();};
        presets.SelectionChangeCommitted+=delegate{ChoosePreset(presets.SelectedIndex);refresh();};
        slotsList.SelectionChangeCommitted+=delegate{Slot(slotsList.SelectedIndex);refresh();};
        automatic.CheckedChanged+=delegate{if(!sync){ToggleLevel();refresh();}};
        fast.CheckedChanged+=delegate{if(!sync){mix.p[14]=fast.Checked?1:0;bank=Bank();Send();refresh();}};
        reduce.CheckedChanged+=delegate{ReduceMotion(reduce.Checked);};
        refresh();
        var close=new Button{Text="返回调音台  (Esc)",Dock=DockStyle.Bottom,Height=43,DialogResult=DialogResult.OK,TabIndex=1};
        table.TabIndex=0;form.Controls.Add(table);form.Controls.Add(close);form.CancelButton=close;
        return form;
    }
    void NativeEditor(){FlushParam();using(var form=ControlPanel())form.ShowDialog(this);}
}
