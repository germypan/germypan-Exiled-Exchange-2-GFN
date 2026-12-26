namespace Gfn;

sealed class FilterGrid : DataGridView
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
        Columns.Add(new DataGridViewTextBoxColumn { HeaderText="Source", ReadOnly=true, Width=106 });
        Columns[5].DisplayIndex=1;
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
            row.Cells[4].ToolTipText = m.Editable ? "Drag either end. Move to the edge to clear the limit." : "No numeric range";
            if (m.Roll is decimal roll)
                row.Cells[4].ToolTipText=m.Low is decimal lo && m.High is decimal hi
                    ? $"Item: {roll:0.#####}   ·   {lo:0.#####} – {hi:0.#####}   ·   {(roll-lo)/(hi-lo):P0}"
                    : $"Item: {roll:0.#####}   ·   Roll bounds unavailable";
            row.Cells[1].ToolTipText = tag + title;
            row.Cells[1].Style.Padding = new Padding(6,0,0,0);
            var source=Source(m);
            row.Cells[5].Value=source.Label;
            row.Cells[5].ToolTipText=source.Label+" · "+tag+m.Name.Trim();
            row.Cells[5].Style.Padding=new Padding(5,0,0,0);
            row.Cells[5].Style.ForeColor=row.Cells[5].Style.SelectionForeColor=source.Ink;
            for (int i=2;i<=3;i++)
            {
                row.Cells[i].ReadOnly = !m.Editable;
                row.Cells[i].ToolTipText = m.Editable ? "Leave blank for no limit" : "No numeric range";
            }
        }
    }

    void WireEvents()
    {
        CellValueChanged += (_,e) =>
        {
            if (e.RowIndex>=0 && e.ColumnIndex is >=0 and <=3) InvalidateCell(4,e.RowIndex);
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
    // The track is a convenience scale, not a limit on the values typed in the grid.
    readonly record struct TrackScale(decimal Low, decimal High, decimal Step, int Start, int Span, bool Bounded=false)
    {
        internal int X(decimal? value, bool upper) => value == null ? Start + (upper ? Span : 0) :
            Start + (int)Math.Round((Math.Clamp(value.Value,Low,High)-Low)*Span/(High-Low));
        internal decimal? Value(int x, bool upper)
        {
            if (!Bounded && (upper ? x>=Start+Span : x<=Start)) return null;
            if (x<=Start) return Low;
            if (x>=Start+Span) return High;
            decimal raw = Low+Math.Clamp(x-Start,0,Span)*(High-Low)/Span;
            return Math.Clamp(Math.Round(raw/Step,MidpointRounding.AwayFromZero)*Step,Low,High);
        }
    }
    (int Row, bool Upper, TrackScale Track)? drag;
    bool Track(int row, int width, out TrackScale scale, out FilterEdit edit)
    {
        scale = default;
        var mod = mods[row];
        var cells = Rows[row].Cells;
        if (!FilterEdit.TryCreate(mod, cells[0].Value is true, cells[2].Value?.ToString(), cells[3].Value?.ToString(),
            out edit, out _) || !mod.Editable) return false;
        FilterEdit.TryCreate(mod,true,mod.Min,mod.Max,out var initial,out _);
        decimal[] values = [0m,initial.Min??0,initial.Max??0,edit.Min??0,edit.Max??0];
        var step = values.Any(v=>v!=Math.Round(v,1)) ? 0.01m : values.Any(v=>v!=Math.Round(v)) ? 0.1m : 1m;
        var low = Math.Floor(values.Min()*1.25m/step)*step;
        var high = Math.Max(10*step,Math.Ceiling(values.Max()*1.25m/step)*step);
        int inset = 10*DeviceDpi/96;
        if (mod.Low is decimal min && mod.High is decimal max && min<max && mod.Roll is decimal actual)
        {
            low=min;
            high=max;
            step=new[]{min,max,actual}.Any(v=>v!=Math.Round(v,1)) ? 0.01m :
                new[]{min,max,actual}.Any(v=>v!=Math.Round(v)) ? 0.1m : 1m;
            inset=Math.Min(width/3,Math.Max(TextRenderer.MeasureText(min.ToString("0.#####"),Font).Width,
                TextRenderer.MeasureText(max.ToString("0.#####"),Font).Width)+7*DeviceDpi/96);
        }
        scale = new(low,high,step,inset,Math.Max(1,width-2*inset),mod.Low!=null && mod.High!=null && mod.Roll!=null);
        if (drag is { } d && d.Row==row) scale=d.Track;
        return true;
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.RowIndex<0 || e.ColumnIndex!=4 || e.Graphics==null) return;
        e.Paint(e.ClipBounds,DataGridViewPaintParts.Background|DataGridViewPaintParts.Border);
        e.Handled=true;
        if (!Track(e.RowIndex,e.CellBounds.Width,out var scale,out var edit)) return;
        int left=e.CellBounds.Left, y=e.CellBounds.Top+e.CellBounds.Height/2;
        int a=left+scale.X(edit.Min,false), b=left+scale.X(edit.Max,true);
        float zoom=DeviceDpi/96f;
        using var rail = new Pen(Skin.Edge,2*zoom);
        using var fill = new Pen(edit.Enabled ? Skin.Accent : Skin.Muted,4*zoom);
        using var handle = new SolidBrush(edit.Enabled ? Skin.Gold : Skin.Muted);
        var graphics=e.Graphics;
        var old=graphics.SmoothingMode;
        graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.DrawLine(rail,left+scale.Start,y,left+scale.Start+scale.Span,y);
        graphics.DrawLine(fill,a,y,b,y);
        foreach (var x in new[]{a,b})
        {
            var r=6*zoom;
            graphics.FillEllipse(handle,x-r,y-r,2*r,2*r);
            if (x==a ? edit.Min==null : edit.Max==null)
                graphics.FillEllipse(Brushes.Black,x-r/2,y-r/2,r,r);
        }
        var mod=mods[e.RowIndex];
        if (mod.Low is decimal low && mod.High is decimal high && mod.Roll is decimal roll && low<high)
        {
            int start=left+scale.Start, end=start+scale.Span;
            int tick=left+scale.X(roll,false);
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding;
            TextRenderer.DrawText(graphics,low.ToString("0.#####"),Font,
                new Rectangle(left,e.CellBounds.Top,scale.Start-4,e.CellBounds.Height),Skin.Text,flags);
            TextRenderer.DrawText(graphics,high.ToString("0.#####"),Font,
                new Rectangle(end+4,e.CellBounds.Top,scale.Start-4,e.CellBounds.Height),Skin.Text,flags);
            int half=Math.Min(e.CellBounds.Height/2-2,(int)(10*zoom));
            using var border=new Pen(Skin.Ink,5*zoom);
            using var marker=new Pen(Color.FromArgb(141,236,255),2*zoom);
            graphics.DrawLine(border,tick,y-half,tick,y+half);
            graphics.DrawLine(marker,tick,y-half,tick,y+half);
        }
        graphics.SmoothingMode=old;
    }

    protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
    {
        base.OnCellMouseDown(e);
        if (e.Button!=MouseButtons.Left || e.RowIndex<0 || e.ColumnIndex!=4 || !EndEdit()) return;
        if (!Track(e.RowIndex,Columns[4].Width,out var track,out var edit)) return;
        int a=track.X(edit.Min,false), b=track.X(edit.Max,true);
        drag = (e.RowIndex, a==b ? e.X>=a : Math.Abs(e.X-a)>Math.Abs(e.X-b), track);
        Capture = true;
        MoveHandle(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag is { } d && e.Button==MouseButtons.Left)
            MoveHandle(e.X-GetCellDisplayRectangle(4,d.Row,false).Left);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag!=null) Capture=false;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && drag is { } d)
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
        if (d.Track.Bounded && value.HasValue) value=Math.Clamp(value.Value,d.Track.Low,d.Track.High);
        var cells=Rows[d.Row].Cells;
        cells[d.Upper?3:2].Value=value?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        cells[0].Value=true;
        InvalidateCell(4,d.Row);
    }

    internal void VerifyHandles(int row)
    {
        if (!Track(row,Columns[4].Width,out var track,out var edit) || edit.Min==null)
            throw new InvalidOperationException("No numeric handles.");
        drag=(row,true,track);
        MoveHandle(track.X(edit.Min,false));
        if (Read(out _)?[row].Max != edit.Min) throw new InvalidOperationException("Max handle failed.");
        drag=(row,false,track);
        MoveHandle(track.Start);
        if (Read(out _)?[row].Min != (track.Bounded ? track.Low : (decimal?)null)) throw new InvalidOperationException("Min handle failed.");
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
        CancelEdit();
        drag=null;
        // Reapplying filters reparses compact OCR text without its Alt intervals.
        values=values.Select(m=>{
            if(m.Low!=null || m.Roll==null) return m;
            var prior=mods.FirstOrDefault(p=>p.Name==m.Name && p.Tag==m.Tag && p.Low!=null &&
                p.Roll!=null && Math.Abs(p.Roll.Value-m.Roll.Value)<=0.5m);
            return prior==null ? m : m with {Roll=prior.Roll,Low=prior.Low,High=prior.High};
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
