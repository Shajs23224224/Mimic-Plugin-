# Fase 7 — Atuendo vanity bloqueado

## Cambio de diseño
Se elimina por completo el NPC Blue Slime que se utilizaba como proxy visual. La transformación ya no crea, mueve ni sincroniza un NPC adicional y tampoco aplica invisibilidad al jugador.

## Apariencia aplicada
En las ranuras sociales/vanity del jugador real:
- Cabeza: Máscara Rey Slime (ID 2493).
- Torso: Vestido Espectral / Spectre Robe (ID 1504).
- Piernas: Pantalones Espectrales / Spectre Pants (ID 1505).

Las piezas se fuerzan desde el servidor durante la sesión activa. El equipo de combate real, accesorios e inventario no se sustituyen. Al revertir, se restauran las tres piezas vanity que el jugador tenía antes de transformarse.

## Habilidades
Se conservan los controladores de movimiento gelatinoso y combate autónomo existentes: esfera gelatinosa, ráfaga de espinas e impacto al aterrizar. La clonación y el núcleo de energía siguen ligados a la sesión SLIME_001.

## Pruebas pendientes
1. Compilar Release contra TShock 6.2.1 / Terraria 1.4.5.8.
2. Verificar que se ven las tres piezas en cliente Android y vanilla.
3. Intentar quitar/cambiar las piezas durante la transformación y comprobar que el servidor las repone.
4. Revertir y comprobar que se restaura el vanity anterior.
5. Confirmar que no aparece ningún NPC adicional al transformarse.
6. Probar las habilidades autónomas y los clones en servidor real.

No se declara validado en juego hasta superar estas pruebas.
