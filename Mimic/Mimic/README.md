# Mimic 1.3 (TShock 6.2.1 · Terraria 1.4.5.8)

Plugin de servidor. No requiere mods ni recursos adicionales en el cliente.

## Instalación
1. Instala el SDK de .NET 9.
2. En la carpeta del proyecto: `dotnet build -c Release`.
3. Copia `bin/Release/net9.0/Mimic.dll` a `ServerPlugins/` y reinicia.
4. Da permisos:
   - `/group addperm default mimic.use`
   - `/group addperm admin mimic.admin`

La primera vez se crea `tshock/Mimic.json`. Los datos de jugadores se guardan en `tshock/MimicData.json`.

## Comandos

- `/mimic <enemigo> [variante]`: selecciona la imitación.
- `/mimic skill 1`: activa la habilidad principal de la familia Slime.
- `/mimic skill 2`: activa la habilidad secundaria/utilidad.
- `/mimic rebote on|off`: activa o desactiva el rebote automático.
- `/mimic off`: restaura apariencia y equipo Vanity original.
- `/mimic list`, `/mimic reload`, `/mimic give <jugador> <enemigo>`.

Las habilidades Slime comparten un cooldown de 2,5 s. Cambiar entre dos variantes de la familia Slime también tiene un cooldown de 2,5 s para evitar intercambiar pasivas en mitad de un combo.

## Familia Slime

Todas las variantes usan la máscara King Slime y un tinte de máscara correspondiente al color de la variante, además del tinte corporal. Comparten inmunidad al daño de caída detectado por la causa nativa del servidor y un rebote al aterrizar que se puede desactivar con `/mimic rebote off`. La hitbox del jugador no se reduce: el servidor vanilla no puede hacer que el cliente atraviese huecos que su colisionador normal no permite.

| Variante | Pasiva | Habilidad 1 | Habilidad 2 |
|---|---|---|---|
| Slime / Azul / Verde | Regeneración, caída cero y rebote | Salto elástico | Pulso gelatinoso que aplica Slimed |
| Pinky | Swiftness y rebote más fuerte | Rebote impulsado | Choque pegajoso |
| Mother Slime | Burst visual y aceleración temporal al recibir un golpe fuerte | Invoca 2 Slimes aliados temporales | Pulso radial |
| Baby Slime | Burst visual y aceleración temporal al recibir un golpe fuerte | Dash corto | Pulso radial |
| Lava Slime | Obsidian Skin | Gota ígnea | Pulso ardiente |
| Dungeon Slime | Defensa básica | Salto pesado | Guardia con Ironskin y Endurance |
| Spiked Jungle / Ice / Cave | Thorns y resistencia breve al retroceso en suelo | Abanico de proyectiles | Guardia espinosa |
| Illuminant Slime | Shine y Spelunker | Destello que confunde enemigos | Dash lateral |
| Rainbow Slime | Polvo cíclico de colores | Proyectil cromático rotatorio | Limpia Poisoned, Bleeding, OnFire y Darkness |
| Queen / King Slime | Mayor rebote, Endurance, Regeneration y Volatile Gelatin | Pisotón | Dash de emergencia |

Los señuelos de Mother Slime quedan rastreados por el estado del jugador y se eliminan al desactivar la imitación, morir o desconectarse. Si el NPC muere antes, el índice se descarta en la siguiente actualización.

## Restricciones técnicas

- Las habilidades se activan mediante comandos de chat; el plugin no intercepta teclas ni añade controles de cliente.
- El dash conserva las colisiones normales del jugador y no es un teletransporte a través de bloques.
- El pulso de gel aplica el debuff del juego a NPC cercanos; los proyectiles y el daño se generan desde el servidor.
- No se altera la tabla de botín de Pinky: la bonificación de monedas requiere intervenir la lógica de drops y queda fuera de esta implementación.
- Los perfiles de bioma y la reducción de daño mágico de Dungeon Slime no están habilitados todavía.
- Los efectos de polvo, proyectiles y movimiento deben validarse en un servidor de prueba con varios clientes.

## Otras funciones

- Las apariencias Vanity se sustituyen al cambiar de imitación y se restaura el Vanity original con `/mimic off`.
- La inmunidad Bleeding del Zombi se aplica desde ResetEffects.
- La familia Slime filtra daño de caída y daño PvE causado por NPC Slime.
- Las imitaciones aéreas usan alas funcionales configuradas por el servidor.

## Lista de pruebas manuales

- [ ] `/mimic slime azul`, `verde`, `pinky`, `mother`, `baby`, `lava`, `dungeon`, `spiked_jungle`, `spiked_ice`, `spiked_cave`, `illuminant`, `rainbow`, `queen`, `king`.
- [ ] Caída desde altura: sin daño en todas las variantes Slime.
- [ ] Aterrizaje: un rebote por contacto; `/mimic rebote off` lo desactiva.
- [ ] `/mimic skill 1` y `/mimic skill 2`: cooldown compartido de 2,5 s.
- [ ] Cambio de variante Slime: cooldown de 2,5 s.
- [ ] Mother Slime: los señuelos aparecen y se eliminan al morir, desconectarse y usar `/mimic off`.
- [ ] Proyectiles, debuffs y polvo visibles para otros clientes.
- [ ] Vanity Slime y color correcto tras cambiar de variante.
- [ ] Caída, lava, PvP y golpes de NPC probados por separado.
- [ ] Todas las referencias NPCID, BuffID, ItemID y ProjectileID existen en el Terraria objetivo.
