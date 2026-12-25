# Fase 3 — Combate y habilidades del Slime

**Versión:** 0.3.0-dev  
**Estado:** controlador de combate y habilidades implementados; validación de API y pruebas de servidor pendientes.

## Habilidades

- **Esfera gelatinosa:** proyectil vanilla configurable, daño base 24 y enfriamiento de 35 ticks.
- **Ráfaga de espinas:** tres proyectiles en abanico, daño base 9 cada uno y enfriamiento de 90 ticks.
- **Impacto gelatinoso:** golpe de área alrededor del Slime, radio base de 120 píxeles, daño base 32 y enfriamiento de 150 ticks.

## Arquitectura y seguridad

- La ejecución se valida en servidor: sesión Slime activa, jugador conectado y vivo, cooldown y objetivos válidos.
- Los proyectiles son creados por el servidor, asignados al jugador y marcados como amistosos/no hostiles.
- El impacto de área sólo afecta NPCs activos, hostiles y vulnerables.
- Los cooldowns se mantienen en memoria y se limpian al perder la sesión.
- Los valores de daño, radio, velocidad, tipos de proyectil y cooldown se pueden ajustar mediante `SlimeCombatSettings`.
- No se consume inventario ni se modifica ORIGINS.

## Representación visual

Para mantener compatibilidad vanilla/Android se usan proyectiles vanilla existentes configurables. La esfera gelatinosa utiliza inicialmente el proyectil visual Bouncy Glowstick (ID 515); las espinas usan Spiky Ball (ID 24). No se introduce contenido cliente ni assets personalizados en esta fase.

## Pendiente de validación

- Compilar contra las DLL exactas de TShock 6.2.1 y Terraria 1.4.5.8.
- Verificar compatibilidad de `NPC.HitInfo`, `StrikeNPC` y `Projectile.NewProjectile` en el paquete objetivo.
- Probar daño, ownership, sincronización, colisiones y cooldowns en servidor dedicado.
- Probar con clientes vanilla y Android.
- No se considera fase cerrada hasta completar estas pruebas. La transformación visual de Fase 1 sigue siendo un requisito previo para el uso real de las habilidades.

## Activación autónoma

- **Esfera gelatinosa:** busca el NPC hostil válido más cercano dentro de `AbilityRangePixels` y dispara automáticamente respetando el cooldown.
- **Ráfaga de espinas:** se dispara automáticamente cuando un objetivo válido entra a 180 píxeles.
- **Impacto gelatinoso:** se activa automáticamente en la transición de aire a suelo, respetando el cooldown. El evento de aterrizaje se detecta en el controlador de movimiento.
- No es necesario ejecutar `/mimic habilidad`; el servidor controla las tres habilidades mientras la sesión Slime está activa.

La esfera apunta al objetivo más cercano; la ráfaga se orienta hacia la dirección actual del jugador. Los proyectiles siguen siendo proxies vanilla. Falta validar API, rendimiento, cooldowns y sincronización en un servidor TShock 6.2.1 real.
