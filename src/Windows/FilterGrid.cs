namespace Gfn;

sealed class FilterGrid : DataGridView, IMessageFilter
{
    Mod[] mods;
    internal FilterGrid(Mod[] modifiers)
    {
        mods = modifiers;
        Dock = DockStyle.Fill;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
        AllowUserToResizeColumns = false;
        AutoGenerateColumns = false;
        MultiSelect = false;
        RowHeadersVisible = false;
        EnableHeadersVisualStyles = false;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        EditMode = DataGridViewEditMode.EditOnEnter;
        BorderStyle = BorderStyle.FixedSingle;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        Columns.Add(new DataGridViewCheckBoxColumn { HeaderText="Use", Width=46 });
        Columns.Add(new DataGridViewTextBoxColumn { HeaderText="Modifier", ReadOnly=true,
            AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill, MinimumWidth=170 });
        foreach (var header in new[] {"Min","Max"})
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText=header, MaxInputLength=20, Width=66,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment=DataGridViewContentAlignment.MiddleRight } });
        Columns.Add(new DataGridViewTextBoxColumn { HeaderText="Range", ReadOnly=true, Width=190 });
        // Keep the edit and slider column indices stable across presets.
        Columns.Add(new DataGridViewTextBoxColumn { HeaderText="Source", ReadOnly=true, Width=91 });
        Columns[5].DisplayIndex=1;
        Columns.Add(new DataGridViewTextBoxColumn { HeaderText="Tier", ReadOnly=true, Width=65 });
        Columns[6].DisplayIndex=2;
        foreach (DataGridViewColumn c in Columns) c.SortMode=DataGridViewColumnSortMode.NotSortable;
        Populate();
        WireEvents();
    }

    internal static (string Label,Color Ink) Source(Mod m) => m.Tag switch
    {
        "unread" => ("OCR ?",Skin.Gold),
        "rune" or "added-rune" => ("Augment",Color.FromArgb(95,210,255)),
        "corrupted" => ("Corrupted",Color.FromArgb(255,123,110)),
        "variant" => ("Variant",Color.FromArgb(255,195,70)),
        "pseudo" => ("Pseudo",Color.FromArgb(161,205,255)),
        "implicit" => ("Implicit",Color.FromArgb(194,164,255)),
        "property" => ("Property",Skin.Muted),
        "explicit" or null when m.Affix=="prefix" => ("Prefix",Skin.Gold),
        "explicit" or null when m.Affix=="suffix" => ("Suffix",Skin.Gold),
        null or "" => ("—",Skin.Muted),
        var t => (char.ToUpperInvariant(t[0])+t[1..],Skin.Text)
    };

    // Numeric position only. Some modifiers are preferable at the lower end.
    internal static Color RollColor(Mod mod)
    {
        if(mod.Roll is not decimal v || mod.Low is not decimal lo || mod.High is not decimal hi ||
            hi<=lo || v<lo || v>hi) return Color.FromArgb(210,222,235);
        return ((v-lo)/(hi-lo)) switch {
            1 => Color.Gold, >=.8m=>Color.LightGreen, >=.5m=>Color.LightSkyBlue, _=>Color.PeachPuff };
    }

    protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
    {
        base.OnCellFormatting(e);
        if(e.RowIndex<0 || e.RowIndex>=mods.Length || e.Value is not string value) return;
        var prefix=e.ColumnIndex switch {
            5=>mods[e.RowIndex].Tag switch {
                "rune" or "added-rune"=>"◆ ", "corrupted"=>"✦ ", "implicit"=>"◇ ", _=>null },
            1=>Rows[e.RowIndex].Cells[1].Tag as string,
            _=>null
        };
        if(prefix!=null) { e.Value=prefix+value; e.FormattingApplied=true; }
    }

    void Populate()
    {
        foreach (var m in mods)
        {
            string tag = m.Affix switch { "prefix"=>"Prefix   ·   ", "suffix"=>"Suffix   ·   ", _=>"" };
            var title=m.Display??m.Name.Trim();
            if (m.Display==null && m.Roll is decimal actual)
                title=title.Count(c=>c=='#')==1 ? title.Replace("#",actual.ToString("0.#####")) : $"{title}  ·  {actual:0.#####}";
            var row = Rows[Rows.Add(m.Enabled,title,m.Editable ? m.Min : "—",m.Editable ? m.Max : "—")];
            if(m.Tag=="unread") {
                row.Cells[0].ReadOnly=true;
                row.Cells[0].ToolTipText="Unconfirmed OCR. Excluded from trade.";
            }
            row.Cells[4].ToolTipText = "No numeric range";
            if (m.Roll is decimal roll)
                row.Cells[4].ToolTipText=m.Low is decimal lo && m.High is decimal hi && lo<hi
                    ? $"Item: {roll:0.#####}   ·   {lo:0.#####} – {hi:0.#####}   ·   {(roll-lo)/(hi-lo):P0}"
                    : LevelScale(m)>0 ? $"Level: {roll} · Search scale only (not item roll bounds)"
                    : $"Item: {roll:0.#####}   ·   Roll bounds unavailable";
            row.Cells[1].ToolTipText = tag + title;
            row.Cells[1].Style.Padding = new Padding(6,0,0,0);
            var source=Source(m);
            var label=string.IsNullOrEmpty(m.Tiers) ? source.Label : source.Label+" · "+m.Tiers;
            row.Cells[5].Value=source.Label;
            if(m.Roll is decimal v && m.Low is decimal low && m.High is decimal high && high>low && v>=low && v<=high)
            {
                var pct=(v-low)/(high-low);
                row.Cells[1].ToolTipText+=$" · {pct:P0} of numeric range";
                if(v==high) {
                    row.Cells[1].Style.ForeColor=Color.Gold;
                    row.Cells[1].Tag="★ ";
                }
            }
            var tier=row.Cells[6];
            tier.Value=m.Tiers?.Replace(" + ","+") ?? "—";
            tier.ToolTipText=m.Tiers??"No tier supplied. For OCR, show advanced modifier details before scanning.";
            tier.Style.ForeColor=tier.Style.SelectionForeColor=m.Tiers switch {
                "T1"=>Color.Gold, "T2"=>Color.LightSkyBlue, null=>Skin.Muted, _=>Skin.Text };
            row.Cells[5].ToolTipText=label+" · "+tag+m.Name.Trim();
            row.Cells[5].Style.Padding=new Padding(5,0,0,0);
            row.Cells[5].Style.ForeColor=row.Cells[5].Style.SelectionForeColor=source.Ink;
            for (int i=2;i<=3;i++)
            {
                row.Cells[i].ReadOnly = !m.Editable;
                row.Cells[i].ToolTipText = m.Editable ? "Type or scroll to adjust. Shift for steps of 10. Leave blank for no limit." : "No numeric range";
            }
        }
    }

    int wheelDelta;
    (int Row,int Column) wheelCell;
    bool retired;
    internal void Retire()
    {
        if(retired || IsDisposed || Disposing) return;
        retired=true;
        Application.RemoveMessageFilter(this);
        ListingsView=null;
        drag=null;
        if(!IsHandleCreated) return;
        ShowCellToolTips=false;
        if(Capture) Capture=false;
        if(IsCurrentCellInEditMode) CancelEdit();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if(!retired) Application.AddMessageFilter(this);
    }
    protected override void OnHandleDestroyed(EventArgs e)
    {
        Application.RemoveMessageFilter(this);
        base.OnHandleDestroyed(e);
    }
    internal ListView? ListingsView {get;set;}
    int listWheel;
    public bool PreFilterMessage(ref Message message)
    {
        if(message.Msg!=0x20A || retired || IsDisposed || Disposing || !Visible || !Enabled || !IsHandleCreated ||
            Control.FromChildHandle(message.HWnd)?.FindForm()!=FindForm()) return false;
        long packed=message.LParam.ToInt64();
        var screenPoint=new Point(unchecked((short)packed),unchecked((short)(packed>>16)));
        if(ListingsView is {IsDisposed:false,Visible:true} list && list.ClientRectangle.Contains(list.PointToClient(screenPoint)))
        {
            listWheel+=unchecked((short)(message.WParam.ToInt64()>>16));
            int steps=listWheel/120;
            listWheel%=120;
            if(steps!=0 && list.TopItem is { } top)
                list.TopItem=list.Items[Math.Clamp(top.Index-steps*3,0,list.Items.Count-1)];
            return true;
        }
        var point=PointToClient(screenPoint);
        var hit=HitTest(point.X,point.Y);
        if(hit.Type!=DataGridViewHitTestType.Cell || hit.ColumnIndex is not (2 or 3) ||
            hit.RowIndex<0 || Rows[hit.RowIndex].Cells[hit.ColumnIndex].ReadOnly) return false;
        if(wheelCell!=(hit.RowIndex,hit.ColumnIndex)) {wheelCell=(hit.RowIndex,hit.ColumnIndex);wheelDelta=0;}
        wheelDelta+=unchecked((short)(message.WParam.ToInt64()>>16));
        int ticks=wheelDelta/120;
        wheelDelta%=120;
        if(ticks!=0) Adjust(hit.RowIndex,hit.ColumnIndex,ticks,(ModifierKeys&Keys.Shift)!=0);
        return true;
    }
    internal void Adjust(int row,int column,int ticks,bool coarse)
    {
        if(!EndEdit()) return;
        var m=mods[row];
        var cells=Rows[row].Cells;
        if(!m.Editable || !FilterEdit.TryCreate(m,true,cells[2].Value?.ToString(),
            cells[3].Value?.ToString(),out var edit,out _)) return;
        bool upper=column==3;
        decimal value=(upper?edit.Max:edit.Min)??m.Roll??(upper?edit.Min:edit.Max)??0;
        decimal step=coarse?10m:value*10%1!=0?.01m:m.DecimalRoll || value%1!=0?.1m:1m;
        value+=ticks*step;
        if(upper && edit.Min is decimal min) value=Math.Max(value,min);
        if(!upper && edit.Max is decimal max) value=Math.Min(value,max);
        cells[column].Value=value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        cells[0].Value=true;
        InvalidateCell(4,row);
    }

    void WireEvents()
    {
        string? beforeEdit=null;
        CellBeginEdit+=(_,e)=>{
            if(e.ColumnIndex is 2 or 3) beforeEdit=Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString();
        };
        CellEndEdit+=(_,e)=>{
            if(retired || Disposing || IsDisposed || e.ColumnIndex is not (2 or 3) ||
                e.RowIndex<0 || e.RowIndex>=Rows.Count) return;
            var cells=Rows[e.RowIndex].Cells;
            if(!cells[0].ReadOnly && cells[e.ColumnIndex].Value?.ToString()!=beforeEdit)
                cells[0].Value=true;
        };
        CellValueChanged += (_,e) =>
        {
            if (!retired && !Disposing && !IsDisposed && e.RowIndex>=0 && e.RowIndex<Rows.Count && e.ColumnIndex is >=0 and <=3) InvalidateCell(4,e.RowIndex);
        };
        CurrentCellDirtyStateChanged += (_,_) =>
        {
            if (CurrentCell is DataGridViewCheckBoxCell && IsCurrentCellDirty) CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        EditingControlShowing += (_,e) =>
        {
            if (e.Control is TextBox box) box.SelectAll();
        };
        ClearSelection();
        CurrentCell = null;
    }

    internal void Restyle()
    {
        ColumnHeadersHeight = Font.Height + 9;
        RowTemplate.Height = Font.Height + 16;
        foreach (DataGridViewRow row in Rows) row.Height = RowTemplate.Height;
        BackgroundColor = Skin.Panel;
        GridColor = Skin.Edge;
        DefaultCellStyle.BackColor = Skin.Panel;
        DefaultCellStyle.ForeColor = Skin.Text;
        DefaultCellStyle.SelectionBackColor = Skin.Highlight;
        DefaultCellStyle.SelectionForeColor = Skin.Gold;
        AlternatingRowsDefaultCellStyle.BackColor = Skin.Ink;
        ColumnHeadersDefaultCellStyle.BackColor = Skin.Button;
        ColumnHeadersDefaultCellStyle.ForeColor = Skin.Gold;
        ColumnHeadersDefaultCellStyle.SelectionBackColor = Skin.Button;
        ColumnHeadersDefaultCellStyle.SelectionForeColor = Skin.Gold;
        foreach (DataGridViewRow row in Rows)
            for (int i=2;i<=3;i++)
            {
                var cell = row.Cells[i];
                cell.Style.BackColor = cell.ReadOnly ? Skin.Panel : Skin.Button;
                cell.Style.ForeColor = cell.ReadOnly ? Skin.Muted : Skin.Gold;
            }
        Invalidate();
    }
    // Same geometry as EE2 StatRollSlider. A search threshold is never a roll bound.
    readonly record struct TrackScale(decimal Low,decimal High,bool DecimalRoll,int Start,int Span)
    {
        internal int X(decimal? value,bool upper) =>
            Start+(int)Math.Round((Math.Clamp(value??(upper?High:Low),Low,High)-Low)*Span/(High-Low));
        internal decimal Value(int x,bool upper)
        {
            if(x<=Start) return Low;
            if(x>=Start+Span) return High;
            var raw=Low+(x-Start)*(High-Low)/Span;
            var factor=!DecimalRoll || Math.Abs(raw)>=10 ? 1m : Math.Abs(raw)<2.3m ? 100m : 10m;
            return Math.Clamp((upper?Math.Ceiling(raw*factor):Math.Floor(raw*factor))/factor,Low,High);
        }
    }
    (int Row, bool Upper, TrackScale Track)? drag;
    // A fixed tier has no variable roll. Give it a search scale only.
    static int LevelScale(Mod mod) => mod.Name.StartsWith("Gem Level:") ||
        (mod.Tag=="skill" && mod.Name.Contains("Level #")) ? 20 :
        System.Text.RegularExpressions.Regex.IsMatch(mod.Name,@"# to (?:the )?level of .*?(skills?|gems?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? 10 : 0;

    bool Track(int row,int width,out TrackScale scale,out FilterEdit edit)
    {
        scale=default;
        var mod=mods[row];
        var cells=Rows[row].Cells;
        if(!FilterEdit.TryCreate(mod,cells[0].Value is true,cells[2].Value?.ToString(),cells[3].Value?.ToString(),
            out edit,out _) || !mod.Editable || mod.Roll is not decimal actual) return false;
        decimal lo=mod.Low??0, hi=mod.High??0;
        if(lo>=hi && LevelScale(mod)>0) { lo=1; hi=Math.Max(actual,LevelScale(mod)); }
        if(lo>=hi || actual<lo || actual>hi) return false;
        int inset=Math.Max(2,3*DeviceDpi/96);
        scale=new(lo,hi,mod.DecimalRoll || lo%1!=0 || hi%1!=0 || actual%1!=0,inset,Math.Max(1,width-2*inset));
        return true;
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if(e.RowIndex<0 || e.ColumnIndex!=4 || e.Graphics==null) return;
        e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border);
        e.Handled=true;
        if(!Track(e.RowIndex,e.CellBounds.Width,out var scale,out var edit)) return;
        var g=e.Graphics;
        int px=Math.Max(1,DeviceDpi/96);
        int height=Math.Min(e.CellBounds.Height-2,20*DeviceDpi/96);
        var box=new Rectangle(e.CellBounds.Left+scale.Start,e.CellBounds.Top+(e.CellBounds.Height-height)/2,scale.Span,height);
        using var rail=new SolidBrush(ControlPaint.Dark(RollColor(mods[e.RowIndex]),.55f));
        g.FillRectangle(rail,box);
        int a=box.Left+scale.X(edit.Min,false)-scale.Start,b=box.Left+scale.X(edit.Max,true)-scale.Start;
        if(edit.Min!=null || edit.Max!=null)
        {
            int w=Math.Min(box.Width,Math.Max(10*px,b-a));
            var selected=new Rectangle(Math.Min(a,box.Right-w),box.Top+px,w,height-2*px);
            var bright=RollColor(mods[e.RowIndex]);
            var dim=Color.FromArgb(141,155,177);
            using var fill=new System.Drawing.Drawing2D.LinearGradientBrush(selected,
                edit.Min==null?bright:dim,edit.Max==null?bright:dim,0f);
            g.FillRectangle(fill,selected);
        }
        int tick=Math.Clamp(e.CellBounds.Left+scale.X(mods[e.RowIndex].Roll,false),box.Left+2*px,box.Right-2*px);
        using var marker=new Pen(Color.Black,2*px);
        g.DrawLine(marker,tick,box.Top,tick,box.Top+height/4);
        g.DrawLine(marker,tick,box.Bottom-height/4,tick,box.Bottom);
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
        var text=Rectangle.Inflate(box,-5*px,0);
        bool hasLimit=edit.Min!=null || edit.Max!=null;
        TextRenderer.DrawText(g,scale.Low.ToString("0.#####"),Font,text,hasLimit && (edit.Min??scale.Low)<=scale.Low?Color.Black:Color.White,flags);
        TextRenderer.DrawText(g,scale.High.ToString("0.#####"),Font,text,hasLimit && (edit.Max??scale.High)>=scale.High?Color.Black:Color.White,flags|TextFormatFlags.Right);
        if(drag is { } d && d.Row==e.RowIndex)
            TextRenderer.DrawText(g,(d.Upper?edit.Max:edit.Min)?.ToString("0.#####"),Font,text,Color.Gold,flags|TextFormatFlags.HorizontalCenter);
    }

    int rangeStart;
    bool movedHandle;
    protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
    {
        base.OnCellMouseClick(e);
        if(retired || Disposing || IsDisposed || e.Button!=MouseButtons.Left ||
            e.RowIndex<0 || e.RowIndex>=Rows.Count || e.ColumnIndex<0 ||
            (e.ColumnIndex==4 && movedHandle)) return;
        var check=Rows[e.RowIndex].Cells[0];
        // The native checkbox toggles its glyph. Handle the padding ourselves.
        if(check.ReadOnly || (e.ColumnIndex==0 && check.GetContentBounds(e.RowIndex).Contains(e.Location))) return;
        check.Value=check.Value is not true;
    }

    protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
    {
        movedHandle=false;
        base.OnCellMouseDown(e);
        if (e.Button!=MouseButtons.Left || e.RowIndex<0 || e.ColumnIndex!=4 || !EndEdit()) return;
        if (!Track(e.RowIndex,Columns[4].Width,out var track,out var edit)) return;
        if(edit.Min.HasValue==edit.Max.HasValue) return;
        drag = (e.RowIndex,edit.Max.HasValue,track);
        Capture = true;
        rangeStart=e.X;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag is { } d && e.Button==MouseButtons.Left)
        {
            int x=e.X-GetCellDisplayRectangle(4,d.Row,false).Left;
            if(!movedHandle && Math.Abs(x-rangeStart)<Math.Max(3,SystemInformation.DragSize.Width/2)) return;
            movedHandle=true;
            MoveHandle(x);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag!=null) Capture=false;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!retired && !Disposing && !IsDisposed && !Capture && drag is { } d && d.Row<Rows.Count)
        {
            drag=null;
            InvalidateCell(4,d.Row);
        }
    }

    void MoveHandle(int x)
    {
        if (drag is not { } d || !Track(d.Row,Columns[4].Width,out _,out var edit)) return;
        decimal? value=d.Track.Value(x,d.Upper);
        if (d.Upper && value<edit.Min) value=edit.Min;
        if (!d.Upper && value>edit.Max) value=edit.Max;
        var cells=Rows[d.Row].Cells;
        cells[d.Upper?3:2].Value=value?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        cells[0].Value=true;
        InvalidateCell(4,d.Row);
    }

    internal void VerifyHandles(int row)
    {
        var check=Rows[row].Cells[0];
        var original=check.Value is true;
        foreach(int col in new[]{1,2,3,4,5,6})
        {
            var click=new DataGridViewCellMouseEventArgs(col,row,5,5,new MouseEventArgs(MouseButtons.Left,1,5,5,0));
            OnCellMouseClick(click);
            if((check.Value is true)==original) throw new InvalidOperationException("Row toggle failed.");
            OnCellMouseClick(click);
            if((check.Value is true)!=original) throw new InvalidOperationException("Row reset failed.");
        }
        if (!Track(row,Columns[4].Width,out var track,out var edit) || edit.Min==null)
            throw new InvalidOperationException("No numeric handles.");
        drag=(row,true,track);
        MoveHandle(track.Start+track.Span+20);
        if (Read(out _)?[row].Max != track.High) throw new InvalidOperationException("Max handle failed.");
        drag=(row,false,track);
        MoveHandle(track.Start);
        if (Read(out _)?[row].Min != track.Low) throw new InvalidOperationException("Min handle failed.");
        drag=null;
        Fill(mods);
    }

    internal FilterEdit[]? Read(out string? error)
    {
        error = null;
        if (!EndEdit()) { error="Finish editing the current value."; return null; }
        var result = new FilterEdit[mods.TakeWhile(m=>m.Tag!="unread").Count()];
        for (int i=0;i<result.Length;i++)
        {
            var cells = Rows[i].Cells;
            if (FilterEdit.TryCreate(mods[i],cells[0].Value is true, cells[2].Value?.ToString(),
                cells[3].Value?.ToString(), out result[i],out error)) continue;
            if (Visible) CurrentCell = cells[2];
            error = $"Row {i+1}: {error}";
            return null;
        }
        return result;
    }

    internal void Fill(Mod[] values)
    {
        if(retired || Disposing || IsDisposed) return;
        drag=null;
        CancelEdit();
        // Reapplying filters reparses compact OCR text without its Alt intervals.
        values=values.Select(m=>{
            if(m.Roll==null) return m;
            var prior=mods.FirstOrDefault(p=>p.Index==m.Index && p.Name==m.Name && p.Tag==m.Tag &&
                p.Roll!=null && Math.Abs(p.Roll.Value-m.Roll.Value)<=0.5m);
            if(prior==null) return m;
            m=m with {Tiers=m.Tiers??prior.Tiers};
            return m.Low!=null || prior.Low==null ? m : m with {Roll=prior.Roll,Low=prior.Low,High=prior.High,DecimalRoll=prior.DecimalRoll};
        }).ToArray();
        if (!mods.SequenceEqual(values))
        {
            Rows.Clear();
            mods=values;
            Populate();
            Restyle();
            ClearSelection();
            CurrentCell=null;
            return;
        }
        for (int i=0;i<values.Length;i++)
        {
            var cells=Rows[i].Cells;
            cells[0].Value=values[i].Enabled;
            if (!values[i].Editable) continue;
            cells[2].Value=values[i].Min;
            cells[3].Value=values[i].Max;
        }
    }
}
