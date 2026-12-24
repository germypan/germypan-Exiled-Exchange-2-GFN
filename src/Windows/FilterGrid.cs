namespace Gfn;

sealed class FilterGrid : DataGridView
{
    readonly Mod[] mods;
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
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText=header, MaxInputLength=20, Width=100,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment=DataGridViewContentAlignment.MiddleRight } });
        foreach (DataGridViewColumn c in Columns) c.SortMode=DataGridViewColumnSortMode.NotSortable;
        foreach (var m in mods)
        {
            string tag = m.Affix switch { "prefix"=>"Prefix   ·   ", "suffix"=>"Suffix   ·   ", _=>"" };
            var row = Rows[Rows.Add(m.Enabled,tag+m.Name.Trim(),m.Editable ? m.Min : "—",m.Editable ? m.Max : "—")];
            row.Cells[1].ToolTipText = tag + m.Name.Trim();
            row.Cells[1].Style.Padding = new Padding(6,0,0,0);
            for (int i=2;i<=3;i++)
            {
                row.Cells[i].ReadOnly = !m.Editable;
                row.Cells[i].ToolTipText = m.Editable ? "Leave blank for no limit" : "No numeric range";
            }
        }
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
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        RowTemplate.Height = ColumnHeadersHeight = Font.Height + 9;
        foreach (DataGridViewRow r in Rows) r.Height = RowTemplate.Height;
    }

    internal FilterEdit[]? Read(out string? error)
    {
        error = null;
        if (!EndEdit()) { error="Finish editing the current value."; return null; }
        var result = new FilterEdit[mods.Length];
        for (int i=0;i<mods.Length;i++)
        {
            var cells = Rows[i].Cells;
            if (FilterEdit.TryCreate(mods[i],cells[0].Value is true, cells[2].Value?.ToString(),
                cells[3].Value?.ToString(), out result[i],out error)) continue;
            CurrentCell = cells[2];
            error = $"Row {i+1}: {error}";
            return null;
        }
        return result;
    }

    internal void Fill(Mod[] values)
    {
        CancelEdit();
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
