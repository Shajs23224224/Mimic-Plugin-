# Mimic 1.2 (TShock 6.2.1 · Terraria 1.4.5.8)

> Sin compilar ni probar: revisa la salida de `dotnet build`.

## Instalación
1. Instala el SDK de .NET 9.
2. En la carpeta del proyecto: `dotnet build -c Release`
3. Copia `bin/Release/net9.0/Mimic.dll` a `ServerPlugins/` y reinicia.
4. Da permisos:
   - `/group addperm default mimic.use`
   - `/group addperm admin mimic.admin`

La primera vez se crea `tshock/Mimic.json`. Los datos de jugadores van en `tshock/MimicData.json`.

## Comandos
`/mimic <enemigo> [variante]`, `/mimic off`, `/mimic list`, `/mimic reload`, `/mimic give <jugador> <enemigo>`

## Comportamiento
- Shadow Dodge: 30 s al bajar al 25 %; se repone tras cada esquive (casi invulnerable).
  Con `"reaplicar_tras_esquivar": false` es un solo esquive, que `/mimic off` no puede retirar antes de 30 s.
- Cooldown: 15 s desde que termina. Para reactivarlo hay que volver a cruzar el 25 %.
- `/mimic off`: los demás buffs caducan en 2 s como máximo.
- La vida se revisa 10 veces por segundo (cubre golpes, caídas, lava y debuffs).
- El 25 % usa la vida máxima base: no cuenta bonos como Lifeforce.
- Apariencia por colores: sin SSC la ven los demás, pero no tú.

## Catálogo ampliado

El catálogo incluye 30 imitaciones principales y 2 variantes de Slime (32 selecciones). Cada entrada define colores, máscara/casco Vanity y buffs temáticos. Las entradas aéreas (`vuelo: true`) habilitan alas funcionales con 180 ticks de vuelo (3 s) y representación visual tipo Angel Wings. Featherfall es un efecto adicional y no sustituye el vuelo.

## Habilidades nuevas
Implementa `IMimicModule`, llama a `Modulos.Registrar(...)` y añade `"modulos": ["nombre"]` en el JSON.
Si se registra desde otro plugin, ejecuta `/mimic reload`.

## Pruebas manuales
- [ ] `/mimic slime azul`: Regeneration constante.
- [ ] `/mimic skeleton` con vida alta: ningún buff.
- [ ] Bajar al 25 %: Ironskin, Endurance y Shadow Dodge.
- [ ] Recibir un golpe: esquiva y el buff vuelve.
- [ ] Curarse tras activarlo: Ironskin/Endurance siguen hasta cumplir los 30 s.
- [ ] Cruzar el umbral durante el cooldown: no se activa. Después: sí.
- [ ] `/mimic off`: sin buffs a los 2 s; colores restaurados.
- [ ] Morir y reaparecer: el mimic sigue.
- [ ] Salir y volver a entrar: el mimic se restaura.
- [ ] `/mimic dragon`: mensaje de error.
- [ ] `/mimic reload` con JSON roto: se mantiene la configuración anterior.
- [ ] PvP: los buffs siguen activos.
