using Gfn;

static class FilterTests
{
    internal static void Run(Action<bool,string> check)
    {
        var mod = new Mod(3, "Damage", true, "20", null, true, "prefix");
        var bounded=mod with {Low=100,High=150,Roll=125};
        check(FilterEdit.TryCreate(bounded,true,"90","160",out var wide,out _) &&
            wide.Min==90 && wide.Max==160,"filters: manual thresholds outside item roll");
        check(FilterEdit.TryCreate(mod, true, " 1,25 ", "2.5", out var edit, out _) &&
            edit == new FilterEdit(3,true,1.25m,2.5m), "filters: comma and dot");
        check(FilterEdit.TryCreate(mod, false, "-5", "", out edit, out _) &&
            edit == new FilterEdit(3,false,-5,null), "filters: negative and disabled");
        check(FilterEdit.TryCreate(mod, true, null, "0", out edit, out _) &&
            edit == new FilterEdit(3,true,null,0), "filters: max only, zero");
        check(FilterEdit.TryCreate(mod, true, ""," ",out edit,out _) &&
            edit == new FilterEdit(3,true,null,null), "filters: both blank");
        check(FilterEdit.TryCreate(mod, true, "7","7",out edit,out _) &&
            edit.Min == edit.Max, "filters: exact value");
        check(!FilterEdit.TryCreate(mod, true,"15","7",out _,out _), "filters: reversed range");
        foreach (var invalid in new[]{"1,2.3","NaN","-","1e5","xx","Infinity"})
            check(!FilterEdit.TryCreate(mod, true,invalid,null,out _,out _),"filters: invalid number");
        check(FilterEdit.TryCreate(mod with { Editable=false },true,"3","5",out edit,out _) &&
            edit.Min == null && edit.Max == null,"filters: nonnumeric row");
    }
}
