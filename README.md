# WafflesPos
Pos desarrollado para escritorio windows, con .Net


Cómo publicar una nueva versión en el futuro?
Cuando realices mejoras en el código y quieras desplegar una nueva versión a tus usuarios:

Incrementa la versión en 

AssemblyInfo.cs
 (ej. 1.0.1) y en 

WafflesPosInstaller.iss
 (AppVersion=1.0.1).
Genera el instalador compilando con Inno Setup o ejecutando 

build_installer.bat
.
Haz git commit y git push.
Ve a GitHub a la sección Releases -> Draft a new release, crea una etiqueta de versión (ej: v1.0.1), adjunta el instalador generado (WafflesPosSetup.exe) y publica el release.


xsmtpsib-bed7011b27979cd534a36d2f988a44fc422150d69296302b5d001b7e35f00a8f-vKHA9F1dxd5mJTZ2
  "EmailTo": "kelwinjohan2@gmail.com",
  "EmailFrom": "c733a7001@smtp-brevo.com",