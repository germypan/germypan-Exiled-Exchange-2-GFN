namespace Gfn;
public static class Page
{
    public const string Html = """
        <!doctype html>
        <html lang="it"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>EE2 · Ricevi da Steam</title>
        <link rel="stylesheet" href="SESSION_PATH/style.css">
        <main>
          <h1>Invia un oggetto a EE2</h1>
          <p>In PoE2, punta l'oggetto e premi Ctrl+C. Torna qui con Shift+Tab.</p>
          <textarea autofocus readonly spellcheck="false" aria-label="Incolla oggetto" placeholder="Clicca qui e premi Ctrl+V"></textarea>
          <p role="status" id="status">In attesa di un oggetto in inglese.</p>
          <p>Il testo dell'oggetto passa tramite Cloudflare se usi il tunnel. Non incollare dati personali.</p>
        </main>
        <script src="SESSION_PATH/app.js"></script>
        </html>
        """;
    public const string Style = """
        body {background:#121c22;color:#e5ebe8;font:18px/1.5 system-ui,sans-serif;margin:0}
        main {max-width:680px;margin:9vh auto;padding:24px}
        h1 {font-size:30px;color:#ffcb86}
        textarea {width:100%;height:90px;box-sizing:border-box;font:inherit;color:white;background:#1f3038;
          border:1px solid #799598;border-radius:8px;padding:20px;resize:none}
        textarea:focus {outline:3px solid #efb960}
        #status {color:#ace6dc;font-weight:600}
        """;
    public const string Script = """
        const input = document.querySelector("textarea");
        const status = document.getElementById("status");
        let busy = false;
        input.addEventListener("paste", async event => {
          event.preventDefault();
          if (busy) return;
          const text = event.clipboardData?.getData("text/plain") || "";
          const lines = text.replace(/^\uFEFF/, "").split(/\r\n|\n|\r/);
          if (text.length > 32768 || !/^Item Class: \S/.test(lines[0]) ||
              !/^Rarity: \S/.test(lines[1]) || !lines.includes("--------")) {
            status.textContent = "Non inviato. Verifica la copia in PoE2 e la lingua inglese.";
            return;
          }
          busy = true;
          status.textContent = "Invio in corso…";
          const control = new AbortController();
          const timer = setTimeout(() => control.abort(), 12000);
          try {
            const response = await fetch("SESSION_PATH", {method:"POST", body:text, signal:control.signal,
              headers:{"X-GFN-Item":"1","Content-Type":"text/plain;charset=UTF-8"},
              cache:"no-store", credentials:"omit", redirect:"error"});
            status.textContent = response.status === 204
              ? "Ricevuto: " + lines[lines.indexOf("--------") - 1] + ". Controlla il bridge sul PC."
              : "Non accettato. Verifica l'oggetto e che la sessione sia ancora aperta.";
          } catch { status.textContent = "Connessione interrotta. Verifica la sessione prima di riprovare."; }
          finally { clearTimeout(timer); busy = false; }
        });
        """;
}
