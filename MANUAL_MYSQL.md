# Manual de Instalación de MySQL para Arcangel POS

## Requisitos

- Windows 10/11 de 64 bits
- Conexión a Internet (para descargar MySQL)
- Permisos de Administrador en la PC

---

## Opción 1: Instalación Automática (Recomendada)

El instalador de Arcangel POS incluye un script que instala MySQL automáticamente.
Simplemente ejecute `ArcangelPosSetup.exe` como Administrador y marque la opción **"Instalar MySQL"**.

Durante la instalación el asistente le pedirá algunos datos que puede personalizar por tienda:

- **Datos de conexión a MySQL:** IP del servidor, puerto, usuario, contraseña y **nombre de la base de datos**.
- **Datos de la tienda:** nombre del negocio, NIT/RUC, dirección y teléfonos.

El script hará todo automáticamente:
- Descargará MySQL 8.0
- Lo instalará como servicio de Windows
- Configurará el puerto por defecto **3306**
- Establecerá el usuario `root` sin contraseña por defecto (puede cambiarla)
- Creará la base de datos con el nombre elegido (por defecto `arcangelv2`)
- Iniciará el servicio automáticamente al encender la PC

> **Nota:** Al abrir la aplicación por primera vez se mostrará un **asistente de configuración inicial**
> donde podrá confirmar los datos de la tienda, elegir un logo (que se convierte automáticamente a `.ico`)
> y verificar la conexión a la base de datos. La contraseña del usuario **admin** será `Ymirkel.21`.

---

## Opción 2: Instalación Manual Paso a Paso

### Paso 1: Descargar MySQL

1. Abra su navegador y vaya a: https://dev.mysql.com/downloads/mysql/
2. Seleccione **Microsoft Windows** como sistema operativo
3. Descargue el archivo **ZIP** (no el MSI) - `mysql-8.0.xx-winx64.zip`
4. Espere a que termine la descarga

### Paso 2: Extraer MySQL

1. Abra el archivo ZIP descargado
2. Extraiga la carpeta a `C:\MySQL\`
3. Al final debe tener una carpeta como: `C:\MySQL\mysql-8.0.40-winx64`

### Paso 3: Crear archivo de configuración (my.ini)

1. Dentro de la carpeta `C:\MySQL\mysql-8.0.40-winx64`, busque el archivo `my.ini`
2. Si no existe, créelo con el siguiente contenido:

```ini
[client]
port=3306
default-character-set=utf8mb4

[mysql]
default-character-set=utf8mb4

[mysqld]
port=3306
basedir="C:/MySQL/mysql-8.0.40-winx64"
datadir="C:/MySQL/mysql-8.0.40-winx64/data"
character-set-server=utf8mb4
default-storage-engine=INNODB
max_allowed_packet=64M
bind-address=127.0.0.1
skip-name-resolve
```

### Paso 4: Inicializar el directorio de datos

1. Abra **CMD como Administrador** (clic derecho > Ejecutar como administrador)
2. Ejecute:
```batch
cd /d "C:\MySQL\mysql-8.0.40-winx64\bin"
mysqld --initialize-insecure --console
```

Esto crea la carpeta `data` con los archivos del sistema. La opción `--initialize-insecure` crea el usuario `root` sin contraseña (la configuraremos después).

### Paso 5: Instalar el servicio de Windows

En la misma ventana de CMD como Administrador, ejecute:

```batch
cd /d "C:\MySQL\mysql-8.0.40-winx64\bin"
mysqld --install MySQL_Arcangel
```

Debería ver el mensaje: `Service successfully installed.`

### Paso 6: Configurar que el servicio inicie automáticamente

```batch
sc config MySQL_Arcangel start=auto
```

### Paso 7: Iniciar MySQL

```batch
net start MySQL_Arcangel
```

### Paso 8: Configurar la contraseña de root (opcional)

Por defecto, `root` queda sin contraseña (esto es lo que Arcangel POS espera por defecto).

Si desea establecer una contraseña, ejecute:

```batch
cd /d "C:\MySQL\mysql-8.0.40-winx64\bin"
mysqladmin -u root -p password SU_CONTRASEÑA
```

Cuando pida la contraseña actual, presione Enter (está vacía).

> Si cambia la contraseña de `root`, deberá indicarla después en el **asistente de configuración** de la aplicación o en `app_settings.json`.

### Paso 9: Verificar que funciona

```batch
cd /d "C:\MySQL\mysql-8.0.40-winx64\bin"
mysql -u root -P 3306
```

Debería ver el prompt de MySQL: `mysql>`.

Escriba `exit` para salir.

### Paso 10: Agregar MySQL al PATH (opcional pero recomendado)

1. Abra **Variables de Entorno** del Sistema
2. En **Variables del sistema**, busque `Path` y edítelo
3. Agregue: `C:\MySQL\mysql-8.0.40-winx64\bin`
4. Guarde y cierre

Esto permite usar `mysql`, `mysqldump`, etc. desde cualquier terminal.

---

## Verificación de que MySQL inicia automáticamente

1. Reinicie su PC
2. Abra CMD y ejecute:
```batch
net start | find "MySQL_Arcangel"
```
3. Debería ver que el servicio `MySQL_Arcangel` está corriendo
4. También puede verificar en `services.msc` (Servicios de Windows):
   - Presione `Win + R`, escriba `services.msc`
   - Busque `MySQL_Arcangel`
   - Verifique que el **Tipo de inicio** sea **Automático**

---

## Solución de Problemas

### Error: "El servicio no se pudo iniciar"
- Asegúrese de ejecutar CMD como **Administrador**
- Verifique que el puerto 3306 no esté ocupado: `netstat -ano | findstr :3306`
- Revise que la carpeta `data` existe y tiene archivos

### Error: "Access denied for user root"
- Detenga el servicio: `net stop MySQL_Arcangel`
- Inicie MySQL sin contraseña: 
  ```batch
  cd /d "C:\MySQL\mysql-8.0.40-winx64\bin"
  mysqld --skip-grant-tables --console
  ```
- En otra terminal, acceda: `mysql -u root -P 3306`
- Ejecute: `FLUSH PRIVILEGES;`
- Cambie la contraseña: `ALTER USER 'root'@'localhost' IDENTIFIED BY 'SU_CONTRASEÑA';`
- Reinicie el servicio

### Error: Puerto 3306 en uso
- Cambie el puerto en `my.ini` (línea `port=XXXX`)
- Reconfigure la conexión en el **asistente de configuración** de la aplicación (o en `app_settings.json`) con el nuevo puerto
- Reinicie el servicio

---

## Puerto y contraseñas usadas por Arcangel POS

| Configuración | Valor |
|--------------|-------|
| Puerto MySQL | 3306 |
| Usuario | root |
| Contraseña (MySQL root) | vacía (por defecto) |
| Base de datos | arcangelv2 (configurable por tienda) |
| Usuario admin de la aplicación | admin |
| Contraseña del usuario admin | Ymirkel.21 |

---

## Configuración inicial de la aplicación (asistente de primer uso)

Al abrir **Arcangel POS** por primera vez (después de instalar y configurar MySQL), se mostrará un
**asistente de configuración inicial** que le permite personalizar cada tienda sin tocar archivos manualmente:

1. **Datos de la tienda:** nombre del negocio, NIT/RUC, dirección y teléfonos.
2. **Logo / Icono:** pulse "Seleccionar imagen" y elija una imagen (JPG/PNG). La aplicación la
   **convierte automáticamente a formato `.ico`** y la usa como icono del sistema.
3. **Base de datos:** indique el servidor, puerto, usuario, contraseña y el **nombre de la base de datos**.
   Puede pulsar **"Probar conexión"** para verificar antes de continuar.
4. Pulse **"Guardar y configurar sistema"**. La aplicación creará la base de datos (si no existe),
   ejecutará el esquema, guardará los datos de la tienda y abrirá el inicio de sesión.

> **Usuarios:** para iniciar sesión utilice el usuario `admin` con la contraseña **`Ymirkel.21`**.

---

## Respaldo de base de datos (Backup)

El sistema incluye un **respaldo automático** de la base de datos para proteger su información.

- Los respaldos se guardan en la carpeta **`Backup`** ubicada en la **raíz de instalación** de la aplicación
  (por ejemplo `C:\SistemaPOS\Backup\backup_arcangelv2_20260906_030000.sql`).
- Se conservan los **últimos 14 respaldos** (los más antiguos se eliminan automáticamente).

### Configuración del respaldo

En la aplicación, vaya a **Configuración → Respaldo de Base de Datos** y podrá:

- **Activar/desactivar** el respaldo automático.
- Elegir la **frecuencia**: diario, semanal (domingos) o cada N días.
- Indicar la **hora** a la que se ejecutará (formato HH:mm, por defecto 03:00).
- Ver la **fecha del último respaldo** y la carpeta de destino.
- Pulsar **"Hacer respaldo ahora"** para generar un respaldo manual al instante.

La aplicación registra una **tarea programada de Windows** (`ArcangelPOS_Backup`) que ejecuta el respaldo
de forma automática aunque la aplicación no esté abierta.

> Verifique la tarea creada con: `schtasks /Query /TN ArcangelPOS_Backup`

---

## Notificaciones por correo

La aplicación puede enviar **notificaciones por correo** al destinatario configurado (el mismo que recibe
el corte Z / cierre de caja).

En **Configuración → Notificaciones por Email**, además de los datos de correo (remitente, SMTP, contraseña
de aplicación y destinatario), puede activar el envío automático al registrarse:

- **Ventas**
- **Apartados**
- **Vales**
- **Devoluciones**

Estos correos se envían al mismo destinatario configurado para el corte Z.
