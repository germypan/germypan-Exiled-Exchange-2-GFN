using System.Diagnostics;
using System.Windows.Automation;

namespace Gfn;

// Use only the named, visible Price check control of the installed EE2 app.
// Never send keystrokes to the game or change the clipboard for a remote item.
internal static class Ee2Field
{
    const string Field = "Price check (Ctrl + V)";
    internal static async Task<string> Search(Receipt receipt, Inbox inbox, CancellationToken token, Action<string> waiting)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(18));
            var request = timeout.Token;
            for (int attempt = 0; ; attempt++)
            {
                var response = await Task.Run(() => Submit(receipt, inbox, request), request).WaitAsync(request);
                if (response != null) return response;
                const string guidance = "Apri Price check in EE2 (Maiusc+Spazio). Il testo sarà inviato appena il campo è visibile.";
                if (attempt == 0) waiting(guidance);
                if (attempt == 14) return "Price check non disponibile. Apri EE2 in inglese e riprova, oppure usa Copia per EE2.";
                await Task.Delay(750, request);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (OperationCanceledException) { return "EE2 non risponde. Controlla il pannello prima di riprovare."; }
        catch (Exception) { return "EE2 non disponibile. Verifica lingua e accessibilità oppure usa Copia per EE2."; }
    }

    static string? Submit(Receipt receipt, Inbox inbox, CancellationToken token)
    {
        bool running = false;
        ValuePattern? target = null;
        var condition = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.NameProperty, Field),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
            new PropertyCondition(AutomationElement.IsEnabledProperty, true));
        foreach (var proc in Process.GetProcessesByName("Exiled Exchange 2"))
        {
            using (proc)
            {
                if (proc.HasExited) continue;
                running = true;
                if (proc.MainWindowHandle == IntPtr.Zero) continue;
                var root = AutomationElement.FromHandle(proc.MainWindowHandle);
                foreach (AutomationElement edit in root.FindAll(TreeScope.Descendants, condition))
                {
                    if (!edit.TryGetCurrentPattern(ValuePattern.Pattern, out var value)) continue;
                    var field = (ValuePattern)value;
                    if (field.Current.IsReadOnly || field.Current.Value.Length != 0) continue;
                    if (target != null) return "Più campi Price check aperti. Lascia una sola finestra EE2.";
                    target = field;
                }
            }
        }
        if (!running) return "Avvia EE2 in inglese per la ricerca con affissi. Il testo è pronto per la copia.";
        if (target == null) return null;
        if (!AutoLookup.Current(receipt, inbox, token)) return "";
        if (target.Current.IsReadOnly || target.Current.Value.Length != 0 || !AutoLookup.Current(receipt, inbox, token))
            return "Campo EE2 occupato. Riprova.";
        target.SetValue(receipt.Item.Text);
        for (int i = 0; i < 10; i++)
        {
            token.ThrowIfCancellationRequested();
            Thread.Sleep(45);
            if (target.Current.Value.Length == 0) return "Testo ricevuto da EE2. Controlla prezzi e filtri nel suo pannello.";
        }
        return "EE2 non ha confermato la ricerca. Controlla il campo Price check.";
    }
}
