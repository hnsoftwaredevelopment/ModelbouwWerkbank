[Setup]
#if TargetArchitecture == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
  #error Modelbouwer only supports TargetArchitecture=x64.
#endif
