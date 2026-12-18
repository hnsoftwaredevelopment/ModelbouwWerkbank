; Modelbouwer-productconfiguratie (KAN-386). Houd AppId stabiel voor upgrades.
; De oude Modelbuilder.iss gebruikte per ongeluk de AppId van SVGViewer ({F03368A6-...}); daardoor wilde de
; installer SVGViewer overschrijven. Modelbouwer heeft sinds KAN-386 een eigen AppId.

#ifndef ProductName
  #define ProductName "Modelbouwer"
#endif
#ifndef ProductVersion
  #define ProductVersion "0.0.0"
#endif
#ifndef ProductVersionName
  #define ProductVersionName ProductVersion
#endif
#ifndef ProductPublisher
  #define ProductPublisher "© HN Software Development"
#endif
#ifndef ProductUrl
  #define ProductUrl "https://hnsoftwaredevelopment.nl/"
#endif
#ifndef AppId
  #define AppId "{{E19E4707-3CAB-4298-B766-7EFB6F25BF1C}"
#endif
#ifndef MainExecutable
  #define MainExecutable "Modelbouwer.exe"
#endif
#ifndef PublishDir
  #define PublishDir "..\Builds\Publish\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\Builds\Installer"
#endif
#ifndef OutputBaseFilename
  #define OutputBaseFilename "ModelbouwerSetup"
#endif

#define SetupIconFile "..\Modelbouwer\Resources\Icons\appicon.ico"
#define WizardImageFile "Assets\developer-logo-wizard.bmp"
#define WizardSmallImageFile "Assets\app-logo-small.bmp"


; Modelbouwer is een machinebrede x64-installatie.
#define PrivilegesRequired "admin"
#define TargetArchitecture "x64"

; Modelbouwer draait op .NET 10 (net10.0-windows). De vaste aka.ms-link van Microsoft geeft altijd de nieuwste
; 10.0-versie van de Desktop Runtime; daarom is er geen vaste hash.
#define DotNetDesktopRuntimeMajor "10"
#define DotNetDesktopRuntimeVersion "10.0"
#define DotNetDesktopRuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define DotNetDesktopRuntimeFileName "windowsdesktop-runtime-10.0-win-x64.exe"
#define DotNetDesktopRuntimeSha256 ""

; KAN-406: de databaseserver die de installer installeert als er nog geen draait. Vaste versie met de SHA-256 die
; MariaDB zelf publiceert (downloads.mariadb.org/rest-api/mariadb/12.3.4/); een andere versie kiezen = beide aanpassen.
#define MariaDbVersion "12.3.4"
#define MariaDbUrl "https://downloads.mariadb.org/rest-api/mariadb/12.3.4/mariadb-12.3.4-winx64.msi"
#define MariaDbFileName "mariadb-12.3.4-winx64.msi"
#define MariaDbSha256 "5defb68d4d899dbd0900759af6cbe01a1dbeaf6b2322134c8fd4793c9b88ecac"
#define MariaDbServiceName "MariaDB"
#define MariaDbPort "3306"
