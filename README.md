# Mimic Plugin

Plugin independiente para TShock 6.2.1, diseñado para complementar ORIGINS sin depender de él.

## Estado

- Fase 1: núcleo y ciclo de transformación implementados parcialmente; adaptador visual pendiente.
- Fase 2: controlador de movimiento gelatinoso desarrollado; validación en servidor pendiente.
- Fase 3: habilidades de combate del Slime desarrolladas; validación en servidor pendiente.
- Fase 4: clonación celular, clones visuales/de combate y Núcleo Gelatinoso desarrollados; validación en servidor pendiente.
- Fase 5: persistencia SQLite por UUID, limpieza de estado y endurecimiento del ciclo de vida; validación en servidor pendiente.
- Fase 6: acceso de jugador sin permiso administrativo; el proxy NPC fue descartado.
- Fase 7: atuendo vanity bloqueado (Máscara Rey Slime + Vestido Espectral + Pantalones Espectrales); sin NPC de transformación. Validación en servidor pendiente.
- Primera especie: `SLIME_001`.

## Compilación

Requiere .NET 9 SDK y una instalación local de TShock 6.2.1. Define `TSHOCK_DIR` con la ruta raíz de TShock.

```bash
dotnet build src/Mimic.csproj -c Release -p:TSHOCK_DIR="/ruta/a/TShock"
```

La transformación visual usa las ranuras de apariencia del jugador real; no crea un NPC sustituto. El atuendo se fuerza mientras la sesión está activa y se restaura al revertir.

## Slime Azul — controles y combate autónomo

Usa `/mimic slime azul` para solicitar la transformación. Mientras la sesión Slime esté activa, el combate funciona automáticamente:

- **Esfera gelatinosa:** busca al enemigo hostil más cercano dentro del alcance y dispara al cumplirse su cooldown.
- **Ráfaga de espinas:** se activa automáticamente cuando un enemigo entra en proximidad.
- **Impacto gelatinoso:** se activa al detectar el aterrizaje después de un salto/caída, si el cooldown está listo.

No se requieren comandos de habilidad. Los comandos de transformación y reversión permanecen disponibles. La transformación conserva el personaje real y bloquea el atuendo vanity mientras la sesión esté activa.
