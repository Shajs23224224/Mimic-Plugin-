# Fase 1 — Núcleo y transformación

**Versión:** 0.1.0-dev  
**Estado:** estructura y ciclo de vida implementados; representación visual pendiente de validación.

## Incluido

- Proyecto independiente para TShock 6.2.1 / .NET 9.
- Registro extensible de especies.
- Especie inicial SLIME_001.
- Gestor de sesiones de transformación.
- Interfaz desacoplada para el adaptador visual.
- Adaptador diferido que rechaza la transformación sin modificar al jugador.
- Comandos /mimic, /mimic especies, /mimic transformar <especie>, /mimic revertir y /mimic estado.
- Limpieza de sesiones al descargar el plugin.
- Configuración inicial y documentación.

## Decisión de seguridad

El protocolo de Terraria no convierte una entidad Player en un NPC mediante una simple propiedad. La representación completa requiere un proxy y sincronización comprobada con clientes vanilla/Android. Por ello, esta fase no oculta al jugador ni crea un NPC proxy experimental. El adaptador actual devuelve un rechazo explícito y evita dejar estados parciales.

## Pruebas pendientes

- Compilar contra la instalación exacta de TShock 6.2.1.
- Confirmar la ubicación real de TerrariaApi.Server.dll en el paquete de servidor.
- Probar carga y descarga del plugin.
- Probar permisos y comandos con jugador conectado.
- Validar el futuro adaptador visual con dos clientes vanilla y Android.

## Compilación local

~~~bash
dotnet build src/Mimic.csproj -c Release -p:TSHOCK_DIR="/ruta/a/TShock"
~~~
