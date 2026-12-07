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

Entrambe le PNG sono in scala di grigi a 8 bit e misurano 1072 × 1448. Il timestamp viene generato per ogni richiesta. Il server disegna su una tela bianca le condizioni attuali e cinque giorni di previsioni Open-Meteo, con temperature in °C e probabilità di precipitazioni. Configura città e coordinate in `appsettings.json` e riavvia il server. La località iniziale è Roma. La cache è condivisa tra gli orientamenti per 15 minuti. Se il provider è irraggiungibile il server mostra gli ultimi dati disponibili oppure una schermata di attesa, e riprova alla prima richiesta dopo un minuto.

Per seguire gli accessi, dalla cartella del progetto esegui:

```powershell
Get-Content .\access.log -Tail 10 -Wait
```

Ogni riga riporta data e ora di Roma, IP, metodo, percorso ed esito. Il log viene scritto anche nel terminale. Le richieste di prova sono in `Paperwhite.TestServer.http`. In ambiente Development la descrizione OpenAPI è disponibile in `/openapi/v1.json`.


## Distribuzione su Debian con Docker e Portainer

### Deploy diretto da Git

Pubblica la cartella del progetto nel repository Git accessibile a Portainer, includendo i sorgenti, il Dockerfile, `.dockerignore`, `appsettings.json` e `compose.git.yaml`. Quest'ultimo usa la directory del progetto come contesto di build e richiede a Compose di ricostruire l'immagine a ogni deploy, riusando la cache Docker.

In **Docker Standalone → Stacks → Add stack → Repository** scegli il nome `paperwhite`, inserisci l'URL HTTPS del repository e il ramo (ad esempio `refs/heads/main`). Per un repository privato configura credenziali con accesso in lettura. In **Compose path** indica `compose.git.yaml` se la cartella del progetto è la radice del repository, oppure `paperwhite-test-server-dotnet/compose.git.yaml` se si trova in quella sottocartella. Aggiungi `LAN_IP` con l'IPv4 LAN del server Debian e premi **Deploy the stack**.

Verifica `http://IP_DEBIAN:8765/health` e `http://IP_DEBIAN:8765/dashboard/portrait.png`. Per aggiornare, fai push delle modifiche sul ramo configurato e ridistribuisci lo stack da Git. Puoi attivare gli aggiornamenti GitOps se disponibili nella tua versione di Portainer. Se hai già avviato lo stack manuale, pianifica il passaggio liberando la porta 8765 e conserva il volume dei log.

### Deploy con immagine costruita a mano

Sul PC copia il pacchetto sorgente via SSH, sostituendo `utente` e `IP_DEBIAN` con i dati del server.

```powershell
scp D:\reposGenerici\kindle\paperwhite-docker.tar.gz utente@IP_DEBIAN:
```

Nella sessione SSH sul server Debian, con un utente abilitato a Docker:

```sh
mkdir -p ~/paperwhite-weather
tar -xzf ~/paperwhite-docker.tar.gz -C ~/paperwhite-weather
cd ~/paperwhite-weather
docker build -t paperwhite-weather:1.0 .
```

La build include la configurazione di Ferrara. Per un'altra località puoi impostare `Weather__City`, `Weather__Latitude` e `Weather__Longitude` nella sezione `environment` del servizio Compose. Le coordinate usano il punto decimale. Il server richiede accesso HTTPS in uscita a `api.open-meteo.com` e `air-quality-api.open-meteo.com`.

In Portainer scegli l'ambiente Docker Standalone dello stesso server, poi **Stacks → Add stack**. Assegna il nome `paperwhite` e carica `compose.yaml` tramite **Upload**, oppure incollalo nel **Web editor**. In **Environment variables** aggiungi `LAN_IP` con l'IPv4 LAN di Debian e premi **Deploy the stack**. La porta 8765 deve essere libera su quell'indirizzo e raggiungibile dalla rete Wi-Fi del Kindle. Il volume nominato conserva `access.log` quando ricrei il container. Le stesse richieste compaiono anche in **Containers → paperwhite → Logs**.

Da un altro dispositivo sulla LAN apri `http://IP_DEBIAN:8765/health` e verifica `{"service":"paperwhite-weather"}`. Apri anche `http://IP_DEBIAN:8765/dashboard/portrait.png` per controllare il rendering Linux e i dati meteo. Nel file `/mnt/us/paperwhite/config` del Kindle imposta `SERVER_URL="http://IP_DEBIAN:8765"` e riavvia la dashboard. Il successivo GET alla PNG nel log conferma la connessione.

### Nome locale con Nginx Proxy Manager (facoltativo)

Crea nel DNS locale un record A, per esempio `meteo.home.arpa`, verso l'IP LAN di Nginx Proxy Manager. In **Hosts → Proxy Hosts → Add Proxy Host** usa quel nome, schema `http`, **Forward Hostname/IP** uguale all'IP LAN di Debian e **Forward Port** `8765`. Lascia **Cache Assets** disattivato per le PNG dinamiche. Per questo nome locale con il Kindle mantieni HTTP e lascia **Force SSL** disattivato. Prova `http://meteo.home.arpa/health`, poi usa `SERVER_URL="http://meteo.home.arpa"`. Con il proxy, nel log dell'app compare l'IP del proxy; con l'accesso diretto puoi distinguere l'IP del Kindle.

Per aggiornare l'app, costruisci la nuova immagine con un tag successivo, cambia `image` nello stack e seleziona **Update the stack**. Mantieni lo stesso nome dello stack e del volume per conservare i log.

