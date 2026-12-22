# Werkinstructies voor ModelbouwWerkbank

## Releasenotes en website

Deze app heeft een pagina op de website van HN Software Development. Releasenotes en website horen bij het werk aan de app. Een release is pas klaar als beide zijn bijgewerkt.

- Projectcode op de website: `modelbouwwerkbank`
- Websiterepository: `hnsoftwaredevelopment/HNSoftwareDevelopmentWebsite` (privé). Meestal staat die naast de map van deze app. Kun je hem niet vinden, vraag dan om het pad.
- Lees daar eerst `Releasenotes/README.md` en `Website/README.md`. Bij verschillen gelden die bestanden.

### Bij elke wijziging

- Merkt een gebruiker iets van de wijziging, zet dan een regel onder `Unreleased` in `CHANGELOG.md` van deze repository. Bestaat het bestand niet, maak het dan aan.
- Ga na of de projectpagina nog klopt: `Website/Content/projecten/modelbouwwerkbank.json`, met de vertalingen in de mappen `en/` en `de/`. Meld wat er moet veranderen.
- Tests, refactoring en updates van pakketten horen niet in de releasenotes en niet op de website.

### Bij een release

De workflow Release kiest het versienummer pas als hij start. Maak daarom eerst de release en daarna de PDF's.

1. Haal in de websiterepository de nieuwste `main` op en maak een branch.
2. Schrijf de teksten `nl.md`, `en.md` en `de.md`. Groepeer per onderdeel, schrijf voor gebruikers en verzin niets. Beschrijf alles sinds de vorige gewone release, dus ook de pre-releases ertussen.
3. Laat de gebruiker de teksten goedkeuren.
4. Start na akkoord de workflow Release met de hand (Actions > Release > Run workflow). Alleen zo ontstaat een gewone release. Lees daarna de tag van die release: dat is de versie voor stap 5 tot en met 7.
5. Zet de teksten in `Releasenotes/bronnen/modelbouwwerkbank/<versie>/`, met de datum van de release.
6. Maak de PDF's in PowerShell 7, op een computer met Word:
   `.\Releasenotes\Maak-Releasenotes.ps1 -Project modelbouwwerkbank -Versie <versie>`
7. Zet na akkoord de PDF's bij de release, met dezelfde opdracht en `-Publiceer`.

Let op: elke samengevoegde pull request maakt automatisch een pre-release. Voeg dus niets samen zonder akkoord.

Versies en downloads komen niet in de JSON. De website haalt ze zelf uit GitHub Releases.

### Altijd

- Vraag toestemming voor elke commit, push, pull request, release en upload.
- Zet nooit wachtwoorden, tokens, licentiesleutels of databasedumps in een repository.
- Schermafbeeldingen bevatten geen persoonsgegevens en geen paden met een gebruikersnaam.
- Sluit af met de melding of releasenotes en website zijn bijgewerkt, of waarom dat niet nodig was.
