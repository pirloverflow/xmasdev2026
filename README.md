# Santa Cloud: storia di come SaaS salvò il Natale (XmasDev2026)
Quest’anno Babbo Natale è nei guai. Le letterine dei bambini arrivano da ogni parte del mondo, in ogni formato possibile. Gli elfi non riescono più a reggere il carico delle richieste. La produzione è in ritardo e la slitta rischia di partire con metà dei regali mancanti.

Disperato, Babbo Natale si è rivolto al team di PirlOverflow: “Mi serve un sistema moderno, scalabile e orchestrato come si deve. Il Natale dipende da voi.”

In questa sessione racconteremo come il team ha progettato SaaS (Santa as a Service), un’architettura distribuita basata su Azure che permette di gestire l’intero flusso delle letterine e coordinare la produzione dei regali. Partiremo da un’app pubblica dove i bambini possono inviare la loro letterina; useremo Azure AI Services per interpretare i desideri dei bambini e salvarli in Azure SQL. Da qui, un’app gestionale interna permette a Babbo Natale di approvare i regali e avviare la produzione tramite un sistema a eventi basato su Azure Service Bus.
Il tutto partendo in locale usando Aspire, che ci consente di modellare, osservare e validare l’intero ecosistema prima del deploy nel cloud.
Una storia natalizia, certo, ma soprattutto un caso concreto di integrazione, orchestrazione e architettura cloud-native su Azure per salvare il Natale… e la reputazione degli elfi.

## Children: invio delle letterine

La dimostrazione di invio usa Azure SQL Database ed Event Hubs Standard
preesistenti e dedicati; non e' una verifica interamente locale e non
provisiona o cancella risorse Azure. Prerequisiti, configurazione esterna,
comandi di avvio e verifiche sono descritti in
[`specs/002-children-letter-submission/quickstart.md`](specs/002-children-letter-submission/quickstart.md).
Usare esclusivamente dati sintetici.

I test unitari non richiedono Azure. IntegrationTests ed EndToEndTests
richiedono le risorse dedicate e le variabili indicate nel quickstart; un
prerequisito mancante deve fallire esplicitamente, senza skip o fallback a
container/emulatori come prova CES. La workflow manuale
`.github/workflows/children-validation.yml` usa GitHub OIDC e secrets/vars
configurati dall'operatore, non credenziali versionate.