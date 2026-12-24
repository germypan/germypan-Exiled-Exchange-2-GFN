namespace Gfn;
public static class Page
{
    public const string Html = """
        <!doctype html>
        <html lang="it"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>OrbScope · Ricevi da Steam</title>
        <link rel="stylesheet" href="SESSION_PATH/style.css">
        <main>
          <h1>Invia un oggetto a OrbScope</h1>
          <p>In PoE2, punta l'oggetto e premi Ctrl+C. Torna qui con Shift+Tab.</p>
          <textarea autofocus readonly spellcheck="false" aria-label="Incolla oggetto" placeholder="Clicca qui e premi Ctrl+V"></textarea>
          <button type="button" id="auto" aria-pressed="false">Attiva lettura al ritorno in Steam</button>
          <p>Facoltativo. Con il tuo permesso, legge gli appunti remoti solo tornando a questa pagina. Invia solo un nuovo oggetto PoE2. Chiudi la pagina per disattivare.</p>
          <p role="status" id="status">In attesa del testo copiato da PoE2.</p>
          <p>Il testo dell'oggetto passa tramite Cloudflare se usi il tunnel. L’incolla avvia la ricerca. Non incollare dati personali.</p>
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
        button {font:inherit;margin-top:12px;padding:8px 14px;background:#1f3038;color:white;border:1px solid #799598;border-radius:6px;cursor:pointer}
        #status {color:#ace6dc;font-weight:600}
        """;
    public const string Script = """
        const input = document.querySelector("textarea");
        const status = document.getElementById("status");
        const toggle = document.getElementById("auto");
        let busy = false, auto = false, last = "", reading = false, epoch = 0;
        function setAuto(enabled) {
          auto = enabled;
          epoch++;
          toggle.setAttribute("aria-pressed", String(auto));
          toggle.textContent = auto ? "Disattiva lettura automatica" : "Attiva lettura al ritorno in Steam";
        }
        async function readRemote() {
          if (!auto || busy || reading || document.hidden || !document.hasFocus()) return;
          const generation = epoch;
          reading = true;
          try {
            const text = await navigator.clipboard.readText();
            if (generation !== epoch || !auto || document.hidden || !document.hasFocus()) return;
            if (text && text !== last) await send(text, true);
            else status.textContent = "Nessun nuovo oggetto. Per ripetere la ricerca premi Ctrl+V.";
          } catch {
            if (generation !== epoch) return;
            setAuto(false);
            status.textContent = "Lettura non consentita dal browser. Usa Ctrl+V per avviare la ricerca.";
          } finally { reading = false; }
        }
        toggle.addEventListener("click", () => {
          setAuto(!auto);
          if (auto) void readRemote();
          else status.textContent = "Lettura automatica disattivata. Usa Ctrl+V.";
        });
        window.addEventListener("focus", readRemote);
        document.addEventListener("visibilitychange", readRemote);
        window.addEventListener("pagehide", () => { setAuto(false); last = ""; });
        input.addEventListener("paste", event => {
          event.preventDefault();
          void send(event.clipboardData?.getData("text/plain") || "", false);
        });
        async function send(text, automatic) {
          if (busy) return;
          const lines = text.replace(/^\uFEFF/, "").split(/\r\n|\n|\r/);
          const headers = [["Item Class: ", "Rarity: "], ["Classe d'objet: ", "Rareté: "],
            ["Gegenstandsklasse: ", "Seltenheit: "], ["Clase de objeto: ", "Rareza: "],
            ["Classe do Item: ", "Raridade: "], ["Класс предмета: ", "Редкость: "],
            ["アイテムクラス: ", "レアリティ: "], ["아이템 종류: ", "아이템 희귀도: "],
            ["物品種類: ", "稀有度: "], ["ชนิดไอเทม: ", "Rarity: "]];
          const split = lines.indexOf("--------");
          if (text.length > 32768 || !headers.some(([a,b]) => lines[0]?.startsWith(a) && lines[1]?.startsWith(b)) ||
              split < 3 || split > 6 || !lines[split-1]?.trim() || !lines.slice(split+1).some(l => l.trim() && l !== "--------")) {
            status.textContent = "Non inviato. Verifica il testo copiato in PoE2.";
            return;
          }
          if (automatic && text === last) return;
          busy = true;
          status.textContent = "Invio in corso…";
          const control = new AbortController();
          const timer = setTimeout(() => control.abort(), 12000);
          try {
            const response = await fetch("SESSION_PATH", {method:"POST", body:text, signal:control.signal,
              headers:{"X-GFN-Item":"1","Content-Type":"text/plain;charset=UTF-8"},
              cache:"no-store", credentials:"omit", redirect:"error"});
            if (response.status === 204) last = text;
            status.textContent = response.status === 204
              ? "Ricevuto: " + lines[lines.indexOf("--------") - 1] + ". Ricerca avviata sul PC: verifica il risultato in OrbScope o EE2."
              : "Non accettato. Controlla la lingua, il testo e la sessione.";
          } catch { status.textContent = "Connessione interrotta. Verifica la sessione prima di riprovare."; }
          finally { clearTimeout(timer); busy = false; }
        }
        """;
}
