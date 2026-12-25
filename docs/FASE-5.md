# Fase 5 — persistencia, integración y robustez

## Persistencia del Núcleo Gelatinoso

- La energía del Slime se guarda en la base SQLite que ya utiliza TShock; no se crea una base paralela.
- La tabla `MimicGelCore` usa el UUID estable del jugador como clave primaria. No se usa el índice temporal del jugador.
- La energía se carga de forma diferida al crear el estado del jugador.
- Los costes y reembolsos se guardan inmediatamente; la regeneración pasiva se guarda como máximo cada cinco segundos.
- Al terminar una transformación o descargar el plugin, los estados residentes se guardan antes de liberarse.
- Los valores recuperados se limitan al máximo configurado para impedir datos fuera de rango.

## Ciclo de vida y seguridad

- La energía de jugadores sin transformación activa se libera de memoria después de guardar.
- Los clones se limpian al dejar de existir la sesión Slime, morir/desconectarse el propietario, expirar o descargar el plugin.
- Cada NPC clonado lleva un marcador de propietario en un campo AI reservado. Antes de mover o eliminar una entidad se comprueba índice, tipo, estilo AI y marcador. Así se evita tocar un NPC ajeno si Terraria reutiliza el mismo índice.
- Los límites de clones, duración, coste y cooldown siguen siendo autoritativos en el servidor.
- No se permite reproducción recursiva de clones; las generaciones no se autoexpanden.

## Comandos

- `/mimic energia`: muestra energía y cantidad de clones.
- `/mimic dividir`: crea un clon de combate si hay energía y espacio.
- `/mimic clon visual`: crea un clon seguidor si hay energía y espacio.

## Compatibilidad y límites conocidos

- Se reutiliza la conexión SQLite de TShock 6.2.1, sin añadir dependencias NuGet.
- La persistencia requiere que TShock proporcione un UUID válido al jugador. Si el UUID no está disponible, la sesión funciona con energía temporal y no se guarda.
- La representación de la transformación del jugador continúa bloqueada por `DeferredVisualAdapter`; esta fase no declara resuelto ese trabajo visual.
- La compilación de CI verifica compatibilidad de compilación, no comportamiento en un servidor real. Aún deben probarse carga/guardado tras reconexión, sincronización de NPC, limpieza y clientes Android/vanilla.
- No se fusiona automáticamente ninguna PR.

## Criterios de aceptación pendientes de servidor

1. Transformar a Slime y comprobar que el Núcleo inicia en el valor configurado.
2. Gastar energía, desconectarse y volver con el mismo UUID; verificar que el valor persiste.
3. Dejar regenerar energía y verificar que se conserva tras reiniciar TShock.
4. Crear clones, revertir/morir/desconectarse y verificar que no quedan NPC huérfanos.
5. Comprobar que un NPC natural que reutilice un índice anterior nunca es movido ni eliminado por Mimic.
6. Repetir con clientes vanilla y Android.
