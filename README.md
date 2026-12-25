# Mimic Plugin

Plugin independiente para TShock 6.2.1, diseñado para complementar ORIGINS sin depender de él.

## Estado

- Fase 1: núcleo y ciclo de transformación implementados parcialmente; adaptador visual pendiente.
- Fase 2: controlador de movimiento gelatinoso desarrollado; validación en servidor pendiente.
- Fase 3: habilidades de combate del Slime desarrolladas; validación en servidor pendiente.
- Fase 4: clonación celular, clones visuales/de combate y Núcleo Gelatinoso desarrollados; validación en servidor pendiente.
- Fase 5: persistencia SQLite por UUID, limpieza de estado y endurecimiento del ciclo de vida; validación en servidor pendiente.
- Fase 6: proxy visual Slime server-side y comando de jugador sin permiso administrativo; validación en servidor pendiente.
- Primera especie: `SLIME_001`.

## Compilación

Requiere .NET 9 SDK y una instalación local de TShock 6.2.1. Define `TSHOCK_DIR` con la ruta raíz de TShock.

```bash
dotnet build src/Mimic.csproj -c Release -p:TSHOCK_DIR="/ruta/a/TShock"
```

La representación visual NPC-jugador se implementará mediante un adaptador de red validado; no se declara completa hasta superar pruebas multijugador con clientes vanilla/Android.

## Slime Azul — controles y combate autónomo

Usa `/mimic slime azul` para solicitar la transformación. Mientras la sesión Slime esté activa, el combate funciona automáticamente:

- **Esfera gelatinosa:** busca al enemigo hostil más cercano dentro del alcance y dispara al cumplirse su cooldown.
- **Ráfaga de espinas:** se activa automáticamente cuando un enemigo entra en proximidad.
- **Impacto gelatinoso:** se activa al detectar el aterrizaje después de un salto/caída, si el cooldown está listo.

No se requieren comandos de habilidad. Los comandos de transformación y reversión permanecen disponibles. La transformación real sigue dependiendo del adaptador visual pendiente de Fase 1.
