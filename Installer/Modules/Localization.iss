; KAN-406: Nederlands, Engels en Duits. De gekozen taal bepaalt ook de taal van de startgegevens in een nieuwe database.
[Languages]
Name: "dutch"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Messages]
dutch.SetupAppTitle={#ProductName} installeren of bijwerken
dutch.SetupWindowTitle={#ProductName} installeren of bijwerken
dutch.ButtonInstall=Installeren
dutch.ReadyLabel1={#ProductName} wordt geïnstalleerd of bijgewerkt.
dutch.ReadyLabel2a=Klik op Installeren om te beginnen.
dutch.ReadyLabel2b=Klik op Installeren om te beginnen.
english.SetupAppTitle=Install or update {#ProductName}
english.SetupWindowTitle=Install or update {#ProductName}
english.ButtonInstall=Install
english.ReadyLabel1={#ProductName} will be installed or updated.
english.ReadyLabel2a=Click Install to start.
english.ReadyLabel2b=Click Install to start.
german.SetupAppTitle={#ProductName} installieren oder aktualisieren
german.SetupWindowTitle={#ProductName} installieren oder aktualisieren
german.ButtonInstall=Installieren
german.ReadyLabel1={#ProductName} wird installiert oder aktualisiert.
german.ReadyLabel2a=Klicke auf Installieren, um zu beginnen.
german.ReadyLabel2b=Klicke auf Installieren, um zu beginnen.

[CustomMessages]
; .NET Desktop Runtime (Prerequisites.iss)
dutch.RuntimeCaption=Vereiste onderdelen
dutch.RuntimeDescription=.NET Desktop Runtime %1 wordt gedownload en geïnstalleerd...
dutch.RuntimeDownloadFailed=Het downloaden van de .NET Desktop Runtime is mislukt:%n%1%n%nControleer je internetverbinding en probeer het opnieuw.
dutch.RuntimeStartFailed=Het installeren van de .NET Desktop Runtime kon niet worden gestart.
dutch.RuntimeInstallFailed=Het installeren van de .NET Desktop Runtime is mislukt (exitcode %1).
english.RuntimeCaption=Required components
english.RuntimeDescription=.NET Desktop Runtime %1 is being downloaded and installed...
english.RuntimeDownloadFailed=Downloading the .NET Desktop Runtime failed:%n%1%n%nCheck your internet connection and try again.
english.RuntimeStartFailed=The installation of the .NET Desktop Runtime could not be started.
english.RuntimeInstallFailed=Installing the .NET Desktop Runtime failed (exit code %1).
german.RuntimeCaption=Erforderliche Komponenten
german.RuntimeDescription=.NET Desktop Runtime %1 wird heruntergeladen und installiert...
german.RuntimeDownloadFailed=Das Herunterladen der .NET Desktop Runtime ist fehlgeschlagen:%n%1%n%nPrüfe deine Internetverbindung und versuche es erneut.
german.RuntimeStartFailed=Die Installation der .NET Desktop Runtime konnte nicht gestartet werden.
german.RuntimeInstallFailed=Die Installation der .NET Desktop Runtime ist fehlgeschlagen (Exitcode %1).

; Database (Database.iss)
dutch.DbPageCaption=Database
dutch.DbPageDescription=Er draait al een databaseserver op deze pc.
dutch.DbPageText=Modelbouwer bewaart je gegevens in een database op deze server. Vul het wachtwoord van de gebruiker root in. Bestaat de database van Modelbouwer nog niet, dan wordt hij aangemaakt.
dutch.DbPasswordLabel=Wachtwoord van root:
dutch.DbPasswordRequired=Vul het wachtwoord van de databaseserver in.
dutch.DbDownloadCaption=Database
dutch.DbDownloadDescription=De databaseserver MariaDB %1 wordt gedownload en geïnstalleerd...
dutch.DbInstalling=De databaseserver wordt geïnstalleerd...
dutch.DbSecretFailed=Er kon geen wachtwoord voor de databaseserver worden gemaakt. Probeer de installatie opnieuw.
dutch.DbDownloadFailed=Het downloaden van de databaseserver is mislukt:%n%1%n%nControleer je internetverbinding en probeer het opnieuw.
dutch.DbInstallStartFailed=Het installeren van de databaseserver kon niet worden gestart.
dutch.DbInstallFailed=Het installeren van de databaseserver is mislukt (exitcode %1).
dutch.DbProvisioning=De database wordt ingericht...
dutch.DbProvisionAccessDenied=De databaseserver weigerde het wachtwoord.
dutch.DbProvisionUnreachable=De databaseserver was niet bereikbaar.
dutch.DbProvisionIncomplete=Er staat al een database van Modelbouwer op de server, maar die is onvolledig.
dutch.DbProvisionFailed=Het inrichten van de database is niet gelukt (code %1).
dutch.DbProvisionLater=Modelbouwer is wel geïnstalleerd. Bij de eerste start kun je de database instellen.
dutch.DbSecretKeep=MariaDB is geïnstalleerd met een wachtwoord dat de installer zelf heeft gekozen, maar Modelbouwer kon het niet bewaren. Noteer dit wachtwoord voor de gebruiker root; je hebt het nodig bij de eerste start van Modelbouwer:%n%n%1
english.DbPageCaption=Database
english.DbPageDescription=A database server is already running on this computer.
english.DbPageText=Modelbouwer keeps your data in a database on this server. Fill in the password of the user root. When the Modelbouwer database does not exist yet, it will be created.
english.DbPasswordLabel=Password of root:
english.DbPasswordRequired=Fill in the password of the database server.
english.DbDownloadCaption=Database
english.DbDownloadDescription=The database server MariaDB %1 is being downloaded and installed...
english.DbInstalling=The database server is being installed...
english.DbSecretFailed=No password could be made for the database server. Please run the installation again.
english.DbDownloadFailed=Downloading the database server failed:%n%1%n%nCheck your internet connection and try again.
english.DbInstallStartFailed=The installation of the database server could not be started.
english.DbInstallFailed=Installing the database server failed (exit code %1).
english.DbProvisioning=Setting up the database...
english.DbProvisionAccessDenied=The database server refused the password.
english.DbProvisionUnreachable=The database server could not be reached.
english.DbProvisionIncomplete=There already is a Modelbouwer database on the server, but it is incomplete.
english.DbProvisionFailed=Setting up the database did not succeed (code %1).
english.DbProvisionLater=Modelbouwer has been installed. You can set up the database at its first start.
english.DbSecretKeep=MariaDB was installed with a password that setup chose itself, but Modelbouwer could not store it. Write down this password for the user root; you need it at the first start of Modelbouwer:%n%n%1
german.DbPageCaption=Datenbank
german.DbPageDescription=Auf diesem Computer läuft bereits ein Datenbankserver.
german.DbPageText=Modelbouwer speichert deine Daten in einer Datenbank auf diesem Server. Gib das Passwort des Benutzers root ein. Gibt es die Datenbank von Modelbouwer noch nicht, wird sie angelegt.
german.DbPasswordLabel=Passwort von root:
german.DbPasswordRequired=Gib das Passwort des Datenbankservers ein.
german.DbDownloadCaption=Datenbank
german.DbDownloadDescription=Der Datenbankserver MariaDB %1 wird heruntergeladen und installiert...
german.DbInstalling=Der Datenbankserver wird installiert...
german.DbSecretFailed=Für den Datenbankserver konnte kein Passwort erstellt werden. Starte die Installation bitte erneut.
german.DbDownloadFailed=Das Herunterladen des Datenbankservers ist fehlgeschlagen:%n%1%n%nPrüfe deine Internetverbindung und versuche es erneut.
german.DbInstallStartFailed=Die Installation des Datenbankservers konnte nicht gestartet werden.
german.DbInstallFailed=Die Installation des Datenbankservers ist fehlgeschlagen (Exitcode %1).
german.DbProvisioning=Die Datenbank wird eingerichtet...
german.DbProvisionAccessDenied=Der Datenbankserver hat das Passwort abgelehnt.
german.DbProvisionUnreachable=Der Datenbankserver war nicht erreichbar.
german.DbProvisionIncomplete=Auf dem Server gibt es bereits eine Datenbank von Modelbouwer, sie ist aber unvollständig.
german.DbProvisionFailed=Das Einrichten der Datenbank ist nicht gelungen (Code %1).
german.DbProvisionLater=Modelbouwer wurde installiert. Beim ersten Start kannst du die Datenbank einrichten.
german.DbSecretKeep=MariaDB wurde mit einem Passwort installiert, das das Setup selbst gewählt hat, aber Modelbouwer konnte es nicht speichern. Notiere dieses Passwort für den Benutzer root; du brauchst es beim ersten Start von Modelbouwer:%n%n%1
