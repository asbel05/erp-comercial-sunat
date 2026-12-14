# MiniVentas

Sistema comercial multi-tienda en **ASP.NET Core MVC (.NET 10)** y **SQL Server** para gestionar catálogos e inventario por sucursal con Kardex, registrar ventas en mostrador con pagos mixtos y emitir comprobantes electrónicos integrados con **SUNAT Beta (UBL 2.1 + SOAP + CDR)**.

**Stack:** .NET 10 (`ASP.NET Core MVC`, Razor) · SQL Server · ADO.NET (Stored Procedures y TVPs) · Bootstrap 5.3 · JavaScript · Polly · xUnit · Docker

---

## Qué problema resuelve

En un comercio minorista en Perú, vender en mostrador exige mantener stock exacto por tienda sin sobreventas, aplicar reglas tributarias (Factura solo con RUC, Boleta identificada sobre S/ 700), aceptar pagos combinados y evitar duplicados o choques de correlativos cuando varios cajeros operan al mismo tiempo.

MiniVentas resuelve este flujo concentrando la consistencia transaccional en **SQL Server**, manteniendo la interfaz ágil en **ASP.NET Core MVC** y desacoplando la comunicación externa con **SUNAT Beta** para que una lentitud o caída del servicio tributario nunca detenga las ventas en caja.

---

## Módulos y Estado Actual

| Módulo | Qué incluye | Estado |
| :--- | :--- | :--- |
| **Seguridad y Sesiones** | Autenticación por cookies con revalidación en vivo, límite de intentos en login, cierre inmediato ante cambio de clave y control por roles (`ADMIN` / `VENDEDOR`). | Implementado |
| **Productos y Precios** | Catálogo con SKU, código de barras, categorías, historial de precios/costos, unidades de medida (Catálogo 03) y afectación IGV (Catálogo 07). | Implementado |
| **Inventario y Kardex** | Control de stock por tienda con mínimo configurable, ajustes manuales y trazabilidad automática de ingresos y salidas. | Implementado |
| **Ventas y Caja** | Buscador por SKU, código de barras o nombre, pagos mixtos, reglas de Boleta/Factura, correlativos a 8 dígitos, ticket 80 mm y comprobante A4. | Implementado |
| **Comprobantes y SUNAT Beta** | Bandeja paginada, generación XML UBL 2.1, firma digital `.pfx`, envío SOAP `sendBill` con reintentos (Polly) y registro de Constancia de Recepción (CDR). | Implementado |
| **Tiendas, Clientes y Usuarios** | Gestión multi-tienda con series activas (`B00x`/`F00x`), clientes según Catálogo 06 SUNAT y vendedores asignados por sucursal. | Implementado |
| **Despachos y Dashboard** | Seguimiento de envíos, guías de remisión, transportistas y resumen operativo diario. | Pendiente |

---

## Decisiones Técnicas Clave

- **Concurrencia e idempotencia en SQL Server:** Las ventas usan bloqueos de fila (`UPDLOCK, HOLDLOCK`) sobre el stock de tienda y la serie activa para evitar sobreventa y duplicidad de correlativos, además de una clave de idempotencia (`operacion_id`) contra doble clic.
- **Integración SUNAT fuera de la transacción SQL:** El envío SOAP y los reintentos con Polly se ejecutan fuera de la base de datos; recién al recibir respuesta se guarda el resultado (`EMITIDO`, `RECHAZADO` o `PENDIENTE` reintentable) de forma atómica.
- **Precisión tributaria peruana:** Conversión de precios con IGV incluido a UBL 2.1 cuadrando líneas y cabecera al céntimo, emisión en zona horaria de Perú (`America/Lima`), exclusión de stock para servicios (`ZZ`) y condición de pago `Contado` en facturas.
- **Secretos fuera del repositorio:** La cadena de conexión, credenciales SOL y certificado `.pfx` se configuran mediante `dotnet user-secrets` o variables de entorno, cargando el certificado solo en memoria al firmar.

---

## Arquitectura y Diagramas

### 1. C4 Nivel 1 — Contexto del Sistema
![Diagrama de Contexto C4 Nivel 1](docs/c4-contexto.png)

### 2. C4 Nivel 2 — Contenedores
![Diagrama de Contenedores C4 Nivel 2](docs/c4-contenedores.png)

### 3. Modelo Entidad-Relación (SQL Server)
![Modelo Entidad-Relación SQL Server](docs/der-sqlserver.png)

### 4. Secuencia Principal — Registro de Venta en POS y Kardex
![Secuencia de Registro de Venta en POS](docs/secuencia-venta-pos.png)

### 5. Secuencia de Integración — Envío a SUNAT Beta (UBL 2.1 + SOAP + CDR)
![Secuencia de Envío a SUNAT Beta](docs/secuencia-envio-sunat.png)

---

## Cómo Levantar el Entorno Local

### 1. Iniciar SQL Server en Docker
Desde la raíz del repositorio:

```bash
docker compose up -d
```

Esto levanta el contenedor `mini-ventas-sql` en el puerto `1433` con collation `Modern_Spanish_CI_AS`.

### 2. Ejecutar los scripts de base de datos
Ejecuta todos los scripts de la carpeta `database/` en orden numérico (`01` al `12`):

**En PowerShell:**
```powershell
Get-ChildItem database\*.sql | Sort-Object Name | ForEach-Object {
    docker cp $_.FullName "mini-ventas-sql:/tmp/$($_.Name)"
    docker exec mini-ventas-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "MiniVentas123!@" -C -f 65001 -b -i "/tmp/$($_.Name)"
    docker exec mini-ventas-sql rm -f "/tmp/$($_.Name)"
}
```

**En Bash:**
```bash
for f in database/*.sql; do
    docker exec -i mini-ventas-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "MiniVentas123!@" -C -f 65001 -b < "$f"
done
```

### 3. Configurar la cadena de conexión (`ConnectionStrings__CadenaSql`)
Puedes definirla como variable de entorno o en `src/MiniVentas/appsettings.Development.json`:

**Opción A — Variable de entorno (PowerShell):**
```powershell
$env:ConnectionStrings__CadenaSql="Server=localhost,1433;Database=MiniVentas;User Id=sa;Password=MiniVentas123!@;TrustServerCertificate=True;Encrypt=False;"
```

**Opción B — `src/MiniVentas/appsettings.Development.json`:**
```json
{
  "ConnectionStrings": {
    "CadenaSql": "Server=localhost,1433;Database=MiniVentas;User Id=sa;Password=MiniVentas123!@;TrustServerCertificate=True;Encrypt=False;"
  }
}
```

### 4. Configurar credenciales de prueba para SUNAT Beta (Opcional para envío)
El archivo `appsettings.json` incluye únicamente los valores públicos de demostración (`EndpointUrl`, `RucEmisor`, `RazonSocialEmisor`). Para habilitar el botón **Enviar a SUNAT** en la bandeja de comprobantes, configura tu usuario SOL Beta y un certificado `.pfx` en Base64 mediante `dotnet user-secrets`:

```powershell
dotnet user-secrets set "Sunat:UsuarioSol" "20000000001MODDATOS" --project src/MiniVentas/MiniVentas.csproj
dotnet user-secrets set "Sunat:ClaveSol" "moddatos" --project src/MiniVentas/MiniVentas.csproj
dotnet user-secrets set "Sunat:CertificadoPassword" "<tu-password-pfx>" --project src/MiniVentas/MiniVentas.csproj
dotnet user-secrets set "Sunat:CertificadoBase64" "<tu-pfx-en-base64>" --project src/MiniVentas/MiniVentas.csproj
```

### 5. Ejecutar la aplicación
```bash
dotnet run --project src/MiniVentas
```

Al iniciar por primera vez en desarrollo, el sistema crea automáticamente el usuario administrador inicial si no existen usuarios registrados:
- **Usuario:** `admin`
- **Contraseña:** `Admin123!`

---

## Ejecutar las Pruebas

La solución incluye pruebas unitarias y pruebas de integración reales contra SQL Server (crean y eliminan automáticamente una base temporal `MiniVentas_Test` sin tocar `MiniVentas`):

```bash
# Suite completa (unitarias + integración SQL Server)
dotnet test MiniVentas.slnx -c Release

# Solo pruebas unitarias (sin requerir SQL Server)
dotnet test tests/MiniVentas.Tests/MiniVentas.Tests.csproj --filter "Categoria!=IntegracionSql"
```
