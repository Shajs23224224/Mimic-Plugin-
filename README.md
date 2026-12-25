# Mimic Plugin

Plugin independiente para TShock 6.2.1, diseñado para complementar ORIGINS sin depender de él.

## Estado

- Fase 1: núcleo y ciclo de transformación implementados parcialmente; adaptador visual pendiente.
- Fase 2: controlador de movimiento gelatinoso desarrollado; validación en servidor pendiente.
- Fase 3: habilidades de combate del Slime desarrolladas; validación en servidor pendiente.
- Primera especie: `SLIME_001`.

## Compilación

Requiere .NET 9 SDK y una instalación local de TShock 6.2.1. Define `TSHOCK_DIR` con la ruta raíz de TShock.

```bash
dotnet build src/Mimic.csproj -c Release -p:TSHOCK_DIR="/ruta/a/TShock"
```

La representación visual NPC-jugador se implementará mediante un adaptador de red validado; no se declara completa hasta superar pruebas multijugador con clientes vanilla/Android.
