# Despliegue individual en Coolify

Crear dos aplicaciones desde `https://github.com/MattyHeartless/Foodies.git`, rama `main`, con build pack **Dockerfile**. No seleccionar Docker Compose. Los Dockerfiles existentes sirven por separado; Compose queda como alternativa local.

## Recursos

| Campo | API | Frontend |
| --- | --- | --- |
| Base Directory / contexto | `/` | `/` |
| Dockerfile Location | `/backend/Foodies.Api/Dockerfile` | `/frontend/Dockerfile` |
| Ports Exposes | `8080` | `3000` |
| Dominio de ejemplo | `https://api.foodies.tudominio.com` | `https://foodies.tudominio.com` |
| Réplicas iniciales | 1 | 1 |

Ambos builds necesitan el contexto en la raíz. Conservar los comandos de arranque y healthchecks de los Dockerfiles. Coolify proporciona el proxy HTTPS; no hacen falta mapeos de puertos al anfitrión.

## Variables de API: runtime, sin disponibilidad durante build

```dotenv
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_HTTP_PORTS=8080
PublicOrigin=https://foodies.tudominio.com
AllowedHosts=foodies.tudominio.com;api.foodies.tudominio.com;localhost;127.0.0.1
ConnectionStrings__Foodies=Server=SERVIDOR_SQL,1433;Database=Foodies;User ID=USUARIO_SQL;Password=REEMPLAZAR;Encrypt=True;TrustServerCertificate=False;
Google__ClientId=REEMPLAZAR
Google__ClientSecret=REEMPLAZAR
Sms__Enabled=false
Sms__Endpoint=https://api.altiria.com/api/rest/sms
Sms__ApiKey=REEMPLAZAR
Sms__From=Foodies
DevelopmentAccess__Enabled=false
PhoneVerification__AllowUnverifiedOrders=false
Media__StoragePath=/data/foodies/media
DataProtection__KeyPath=/data/foodies/keys
```

PublicOrigin es el dominio del **frontend**, sin barra final. Sustituir los ejemplos por los valores privados de producción en Coolify. SQL debe ser accesible desde el contenedor: localhost apunta a la propia API. Si SQL está en Docker, compartir red y usar su nombre DNS real. No asumir que host.docker.internal existe en Linux sin configurar el host gateway. Ajustar TLS al certificado del SQL de destino. Las migraciones solo admiten bases cuyo nombre comience por Foodies; no usar contribuciones.

## Volúmenes de API

En Persistent Storage agregar:

| Nombre sugerido | Destination Path |
| --- | --- |
| foodies-media | `/data/foodies/media` |
| foodies-keys | `/data/foodies/keys` |

El primero guarda portadas y fotos de platillos; el segundo las claves de cookies, CSRF y OAuth. La API corre como UID 1654: comprobar escritura en ambos montajes. Los bind mounts o datos copiados necesitan permisos compatibles. Conservarlos en actualizaciones y respaldarlos junto con SQL. El frontend no necesita volumen.

Para conservar datos locales, restaurar la base Foodies y copiar el contenido de `backend/Foodies.Api/App_Data/media` al volumen, conservando `stores/{id}/{archivo}` y sus permisos. Las referencias de SQL y los archivos deben corresponder al mismo respaldo.

## Variables de frontend

Configurar como **disponible durante build**:

```dotenv
API_ORIGIN=https://api.foodies.tudominio.com
```

El Dockerfile declara y consume ARG API_ORIGIN. Si la versión de Coolify muestra la opción Advanced > Build > Build arguments, seleccionar Managed manually in Dockerfile. Cambiar esta variable requiere reconstruir el frontend. El valor no lleva /api ni barra final.

Esta guía utiliza el dominio HTTPS de API como destino estable del proxy Next.js. El navegador sigue llamando a `/api/*` del frontend, sin cambios de CORS. Como alternativa, ambos recursos pueden compartir una red Docker y usar `http://ALIAS_REAL_API:8080`: comprobar DNS/conectividad y añadir ese alias a AllowedHosts. No usar una IP efímera ni asumir que el alias api existe.

PORT=3000, HOSTNAME=0.0.0.0, NODE_ENV=production, standalone y la desactivación de la redirección local ya están definidos en el Dockerfile. El frontend no recibe secretos de SQL, Google ni SMS. FOODIES_WEB_PORT, FOODIES_API_PORT y FOODIES_API_ORIGIN pertenecen al Compose alternativo y no se necesitan aquí.

Altiria solo acepta peticiones desde las IP registradas en la cuenta: registrar la IP pública de salida del servidor de la API.

Mantener inicialmente `Sms__Enabled=false` mientras se revisan datos restaurados y la cola de notificaciones, pues los avisos pendientes se procesan al habilitar el gateway.

## Orden de publicación

1. Publicar los commits con `git push origin main` y conectar el repositorio en ambos recursos.
2. Preparar DNS, SQL, variables y volúmenes. Desplegar API primero con SMS deshabilitado.
3. Aplicar migraciones explícitamente. En la terminal del contenedor API, desde `/app`:

   ```sh
   dotnet Foodies.Api.dll --migrate
   ```

   En una base vacía, el healthcheck puede fallar hasta migrar. Si Coolify retira el contenedor antes de abrir terminal, ejecutar ese comando como trabajo puntual con la imagen nueva y sus mismas variables y volúmenes desde el servidor. No dejar --migrate como arranque permanente: termina sin servir HTTP. Production crea el esquema sin datos demo.

4. Comprobar `https://api.foodies.tudominio.com/api/v1/health` y conexión SQL. Desplegar frontend con API_ORIGIN y comprobar también `https://foodies.tudominio.com/api/v1/health`.
5. Configurar Google y probar login. Si no se restauró un administrador, añadir temporalmente el secreto runtime FOODIES_PLATFORM_PASSWORD en Coolify, redesplegar API y ejecutar en su terminal:

   ```sh
   dotnet Foodies.Api.dll --operator platform-admin admin@tudominio.com "Administrador"
   ```

   Quitar la variable temporal y redesplegar tras provisionar la cuenta.

6. Revisar cola SMS restaurada y teléfono de avisos de cada tienda. Activar Sms__Enabled=true, redesplegar API y probar PIN, pedido nuevo a cocina, listo al cliente y cancelación al cliente (antes de Listo). Verificar entrega real al celular; cada texto cabe en un solo SMS (máximo 160 caracteres).

Las migraciones no se ejecutan automáticamente al arrancar. Para actualizaciones, respaldar primero y ejecutar las migraciones de la imagen nueva una vez, coordinando tráfico cuando cambie el esquema. El pre-deployment de Coolify se omite en el primer despliegue y usa el contenedor anterior en actualizaciones. El post-deployment usa el nuevo, pero su fallo no cambia el estado exitoso del despliegue: revisar resultado y salud si se automatiza ahí.

## Google y proxy

Configurar en el cliente OAuth web correcto:

- Origen: `https://foodies.tudominio.com`.
- Callback: `https://foodies.tudominio.com/api/v1/auth/google/callback`.

El callback va al frontend, que lo reenvía a API. PublicOrigin debe coincidir. Conservar las URLs locales si se seguirá desarrollando localmente.

Permitir solicitudes de al menos 6 MB en ambos proxies para las imágenes de hasta 5 MB más multipart, conservar cookies/redirecciones y evitar buffering de text/event-stream para cocina. Validar desde móvil login, portada, perfil y flujo de pedidos; los healthchecks no sustituyen esas pruebas.

## Referencias

- [Dockerfile, build arguments y comandos de despliegue en Coolify](https://coolify.io/docs/applications/builds/dockerfile).
- [Almacenamiento persistente en Coolify](https://coolify.io/docs/applications/configuration/persistent-storage).
- [OAuth web de Google](https://developers.google.com/identity/protocols/oauth2/web-server).
