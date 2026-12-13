# Server di prova per Paperwhite su .NET 11

Con l'SDK .NET 11, avvia il server dalla cartella del progetto. Per usare lo stesso indirizzo del server Node, libera prima la porta 8765 su quell'indirizzo.

```powershell
dotnet run -- 192.168.188.197
```

Il Kindle può continuare a usare `SERVER_URL="http://192.168.188.197:8765"`. Per una prova sul solo PC, esegui `dotnet run` e apri `http://127.0.0.1:8765`.

| Percorso | Risposta |
|---|---|
| `/health` | `{"service":"paperwhite-weather"}` |
| `/dashboard/portrait.png` | Schermata verticale con data e ora di Roma |
| `/dashboard/landscape.png` | Schermata orizzontale con data e ora di Roma, ruotata per il framebuffer del Kindle |

Entrambe le PNG sono in scala di grigi a 8 bit e misurano 1072 × 1448. Prima di generare la PNG, il server inverte i livelli di grigio per ottenere testo e icone chiari su sfondo nero. Il timestamp viene generato per ogni richiesta. La schermata mostra le condizioni attuali e cinque giorni di previsioni Open-Meteo, con temperature in °C e probabilità di precipitazioni. Configura città e coordinate in `appsettings.json` e riavvia il server. La località iniziale è Ferrara. La cache è condivisa tra gli orientamenti per 15 minuti. Se il provider è irraggiungibile il server mostra gli ultimi dati disponibili oppure una schermata di attesa, e riprova alla prima richiesta dopo un minuto.

Per seguire gli accessi, dalla cartella del progetto esegui:

```powershell
Get-Content .\access.log -Tail 10 -Wait
```

Ogni riga riporta data e ora di Roma, IP, metodo, percorso ed esito. Il log viene scritto anche nel terminale. Le richieste di prova sono in `Paperwhite.TestServer.http`. In ambiente Development la descrizione OpenAPI è disponibile in `/openapi/v1.json`.


## Deploy da Git con Portainer

Lo stack usa Docker Standalone sullo stesso host Linux di Portainer. Con la configurazione predefinita di Docker, la porta viene pubblicata su tutte le interfacce di rete dell'host. Il Kindle deve poter raggiungere la porta sulla LAN. Il server richiede accesso HTTPS in uscita a `api.open-meteo.com` e `air-quality-api.open-meteo.com`.

| Variabile dello stack | Valore |
|---|---|
| `PAPERWHITE_PORT` | Porta pubblicata sull'host. Valore predefinito `8765`. |
| `Weather__City`, `Weather__Latitude`, `Weather__Longitude` | Facoltative. Impostale insieme per cambiare località. Usa il punto decimale per le coordinate. |

Pubblica i file sul ramo che userà Portainer. Nell'ambiente Docker Standalone locale apri **Stacks → Add stack → Repository**.

1. Assegna allo stack il nome `paperwhite`.
2. Inserisci l'URL HTTPS del repository e il riferimento del ramo, ad esempio `refs/heads/main`. Per un repository privato configura credenziali con accesso in lettura.
3. In **Compose path** inserisci `compose.git.yaml`. Il [file Compose](../compose.git.yaml) è nella radice del repository e usa `paperwhite-server-dotnet` come contesto di build.
4. Seleziona **Deploy the stack**. Se vuoi personalizzare porta o località, imposta prima le variabili facoltative in **Environment variables**.

Per aggiornare, fai push sul ramo configurato e ridistribuisci lo stack da Git.

### Verifica e log

Controlla in Portainer che il container risulti **healthy**. Da un dispositivo sulla LAN apri `http://IP_HOST:8765/health` e verifica che risponda con `{"service":"paperwhite-weather"}`. Apri anche `http://IP_HOST:8765/dashboard/portrait.png` per verificare il rendering e i dati meteo. Nel file `/mnt/us/paperwhite/config` del Kindle imposta `SERVER_URL="http://IP_HOST:8765"` e riavvia la dashboard. Usa la porta pubblicata se hai modificato `PAPERWHITE_PORT`.

Il volume `access_logs` conserva `access.log` quando ricrei il container. Mantieni lo stesso nome dello stack e conserva il volume durante gli aggiornamenti. Le richieste compaiono anche nella scheda **Logs** del container in Portainer.

### Nome locale con Nginx Proxy Manager (facoltativo)

Crea nel DNS locale un record A, per esempio `meteo.home.arpa`, verso l'IP LAN di Nginx Proxy Manager. In **Hosts → Proxy Hosts → Add Proxy Host** usa quel nome, schema `http`, **Forward Hostname/IP** uguale all'IP LAN di Debian e **Forward Port** `8765`. Lascia **Cache Assets** disattivato per le PNG dinamiche. Per questo nome locale con il Kindle mantieni HTTP e lascia **Force SSL** disattivato. Prova `http://meteo.home.arpa/health`, poi usa `SERVER_URL="http://meteo.home.arpa"`. Con il proxy, nel log dell'app compare l'IP del proxy; con l'accesso diretto puoi distinguere l'IP del Kindle.

