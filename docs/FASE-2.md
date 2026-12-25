# Fase 2 — Biología, física y movilidad gelatinosa

**Versión:** 0.2.0-dev  
**Estado:** controlador de movimiento implementado; integración visual y pruebas de servidor pendientes.

## Incluido

- Perfil de movimiento independiente para `SLIME_001`.
- Aceleración horizontal en suelo y aire, límite de velocidad y fricción.
- Salto con detección de pulsación nueva y enfriamiento mínimo.
- Límite de velocidad de caída.
- Inmunidad a daño por caída durante la sesión, restaurando el valor previo al terminar.
- Estado transitorio de compresión al aterrizar y estiramiento al ascender, preparado para el adaptador visual.
- Limpieza de estados cuando la sesión termina, el jugador muere o deja de estar activo.
- La resolución de colisiones y el movimiento de posición siguen a cargo del motor de Terraria.

## Seguridad y límites

El controlador sólo procesa sesiones activas de la especie `SLIME_001`. No modifica inventario, raza, calidad, atributos de ORIGINS, dimensiones del jugador ni paquetes de red. No crea NPCs ni clones. Los parámetros se validan al construir el controlador.

El adaptador visual de Fase 1 continúa diferido. Por ello, el comando de transformación aún no puede crear una sesión funcional: esta fase queda preparada pero no se activa artificialmente.

## Pendiente de validación

- Compilar contra las DLL exactas de TShock 6.2.1.
- Verificar orden del hook `GameUpdate` y comportamiento real de los controles en servidor.
- Medir salto, aceleración, fricción y caída en mundo de prueba.
- Probar con dos clientes vanilla, incluyendo Android.
- Conectar `Squash` y `Stretch` al adaptador visual cuando la Fase 1 lo permita.
- Confirmar que no existe conflicto con otros plugins que alteren velocidad o inmunidad a caída.

## Criterio de aceptación

La fase no se considera cerrada hasta que la compilación y las pruebas en servidor dedicado demuestren movimiento estable, restauración de flags y ausencia de estados residuales tras revertir, morir o desconectarse.


## Evento de aterrizaje para combate

El controlador detecta la transición de aire a suelo una sola vez por aterrizaje y emite el evento que consume el combate autónomo del Slime. El impacto gelatinoso se ejecuta desde ese evento, no desde un comando. La integración queda sujeta a pruebas de movimiento y sincronización en servidor dedicado.
