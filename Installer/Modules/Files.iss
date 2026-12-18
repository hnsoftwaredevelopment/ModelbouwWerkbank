[Files]
; Laat Inno Setup bestaande bestanden bijwerken. Verwijder tijdens een upgrade
; geen algemene bestandsmaskers: vooral het tijdelijk verwijderen van de .exe
; kan bestaande pins in Start en de taakbalk ongeldig maken.
; De configuratie uit de publish-map (localhost) gaat niet mee: zie hieronder (KAN-386).
; Een Syncfusion-licentie en debugsymbolen (pdb) gaan nooit mee, ook niet als ze nog in een oude publish-map staan (KAN-387).
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "\Resources\Config\modelbouwer.config,\Resources\Config\modelbouwer.config.*,SyncfusionLicense*,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

; Een geïnstalleerde versie verbindt met de NAS. Alleen bij een eerste installatie; een bestaande configuratie
; (bijvoorbeeld een ander adres) blijft bij een upgrade staan.
Source: "{#NasConfigFile}"; DestDir: "{app}\Resources\Config"; DestName: "modelbouwer.config"; Flags: onlyifdoesntexist uninsneveruninstall

[InstallDelete]
; Snelkoppelingen van de oude installer, die nog Modelbuilder heette (KAN-386).
Type: files; Name: "{autoprograms}\Modelbuilder.lnk"
Type: files; Name: "{autodesktop}\Modelbuilder.lnk"
; Testinstallers van KAN-386 zetten de snelkoppeling nog direct in het menu Start, niet in de map {group}.
Type: files; Name: "{autoprograms}\{#ProductName}.lnk"

[Dirs]
; KAN-421: de database-instellingen van het instelvenster staan versleuteld in ProgramData, voor alle gebruikers
; van deze pc. Gebruikers mogen ze wijzigen; bij verwijderen van de app blijven ze staan, net als de database.
Name: "{commonappdata}\Modelbouwer"; Permissions: users-modify; Flags: uninsneveruninstall
