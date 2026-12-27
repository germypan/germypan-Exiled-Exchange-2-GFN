# OrbScope · Windows 11 x64 · installazione e aggiornamento

Il pacchetto contiene un programma autonomo (non richiede .NET preinstallato) e un installer PowerShell facoltativo. Non è firmato. Non è un installer di Exiled Exchange 2, Steam o Cloudflare.

1. Per una versione pubblicata apri [Releases](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases). Per una build di prova accedi a GitHub e apri [Actions](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/actions/workflows/windows.yml). Scegli una build riuscita su main, verifica il commit e scarica l'artefatto per Windows x64. Le build scadono dopo 14 giorni. Non usare pacchetti da fonti sconosciute.
2. Confronta il SHA256 dello ZIP con il file .sha256 della release o il digest dell’artefatto sul run di GitHub, quando disponibile. Estrai l'intera cartella, apri PowerShell in quella cartella e controlla che l'hash dell'eseguibile corrisponda a SHA256SUMS.txt:

       Get-FileHash .\OrbScope.exe -Algorithm SHA256
       Get-Content .\SHA256SUMS.txt

   Il manifest accanto al programma verifica l'integrità della copia ma non autentica l'autore. Non ignorare un hash diverso, avvisi di sicurezza o criteri del PC.
3. Per la prova portatile apri OrbScope.exe. Non serve installare. Per installare nel profilo utente, chiudi l'app e usa:

       .\Installa.ps1 -Mode Verify
       .\Installa.ps1 -Mode Install

   L'installer ricontrolla l'hash, copia l'eseguibile in %LOCALAPPDATA%\Programs\OrbScope e crea il collegamento nel menu Start. Non richiede privilegi amministrativi. Se i criteri locali non consentono script, usa la versione portatile senza modificare i criteri.
4. **Passaggio da EE2-GFN a OrbScope:** se hai usato l’installer della 0.2.0, chiudi entrambe le app e usa `.\Installa.ps1 -Mode Migrate` al posto di Install. Solo dopo aver verificato OrbScope, rimuove il vecchio eseguibile gestito, il relativo hash e il collegamento al menu Start. Non tocca EE2 originale, cloudflared, altri file o copie portatili. Se usavi la versione portatile, basta estrarre il nuovo ZIP in una cartella separata e aprire OrbScope.exe.
5. Per aggiornare manualmente chiudi il programma, scarica il pacchetto successivo, verifica nuovamente e ripeti Install. L'installer non sovrascrive una cartella non gestita, un file installato modificato o una versione più recente.
6. Per rimuovere l'installazione: chiudi il programma e usa lo script del pacchetto con `-Mode Remove`. Non rimuove EE2 originale, cloudflared o altri file. Se usi la versione portatile, elimina la cartella estratta.

Il parser e il runtime sono inclusi. Non installare EE2 o Node.js per usare OrbScope. Ctrl+Alt+D su GFN usa l’OCR integrato senza Steam o cloudflared. Il relay Steam è opzionale e richiede cloudflared. La lettura a schermo prova Windows OCR in inglese se disponibile, altrimenti usa Tesseract integrato. Non installare MaxOverlay o Python. La cattura OCR è limitata al monitor principale di Windows; non serve un pacchetto lingua di Windows. Le librerie Windows SDK sono soggette ai [termini Microsoft](https://aka.ms/WinSDKLicenseURL).

## Sincronizzazione locale dei sorgenti e della versione portatile

Scarica [Sync-OrbScope.ps1](../scripts/Sync-OrbScope.ps1) e apri PowerShell nella cartella in cui hai salvato lo script. Esegui `.\Sync-OrbScope.ps1 -Root "$env:USERPROFILE\Desktop\OrbScope"` come utente normale. Per i sorgenti serve Git per Windows. Il comando clona nella cartella vuota o in `sorgenti` se la cartella contiene già altri file. Se il clone è già presente, aggiorna solo un ramo main pulito con il remoto corretto e senza creare merge. Non invia modifiche a GitHub.

Lo script scarica l'ultima release pubblicata, controlla il digest SHA256 e scompatta in `releases\vX.Y.Z` senza sovrascrivere una versione esistente. Non avvia l'eseguibile. Se non hai Git, scarica solo il programma.

## Aggiornamenti automatici da GitHub

OrbScope controlla la release stabile all’avvio e ogni sei ore. Se trova una versione più recente scarica lo ZIP in background, verifica il digest SHA256 pubblicato da GitHub e il manifest interno e controlla la versione di OrbScope.exe. I controlli di integrità non equivalgono a una firma digitale.

Alla chiusura sostituisce il programma e aggiorna il manifest locale, mantenendo impostazioni e una copia OrbScope.exe.previous. Con **Updates → Install and restart** OrbScope si riapre automaticamente dopo l'installazione riuscita. Chiudendo normalmente con la X, OrbScope installa l'aggiornamento pronto e resta chiuso. La cartella deve essere scrivibile. Puoi disattivare il controllo in **Settings → Auto-update from GitHub**. Per avviare il download manualmente usa **Updates → Check and download now**. Se il download viene interrotto, riprova al prossimo avvio.

## Impostazioni

Le modifiche valide si applicano e si salvano subito. **Save** lascia aperto il pannello. **Save and close** salva e chiude. In **Currency · F6** puoi scegliere la valuta e il formato. **Status bar size** e **Bar opacity** regolano la barra di stato.
