# Mimic Plugin

Plugin independiente para TShock 6.2.1, diseñado para complementar ORIGINS sin depender de él.

## Estado

- Fase 1: núcleo y ciclo de transformación implementados parcialmente; adaptador visual pendiente.
- Fase 2: controlador de movimiento gelatinoso desarrollado; validación en servidor pendiente.
- Fase 3: habilidades de combate del Slime desarrolladas; validación en servidor pendiente.
- Fase 4: clonación celular, clones visuales/de combate y Núcleo Gelatinoso desarrollados; validación en servidor pendiente.
- Fase 5: persistencia SQLite por UUID, limpieza de estado y endurecimiento del ciclo de vida; validación en servidor pendiente.
- Fase 6 (corrección inicial): comando público sin permiso TShock obligatorio; adaptador visual NPC-jugador aún pendiente de implementación y validación.
- Primera especie: `SLIME_001`.

## Comando público

`/mimic` está registrado sin nodo de permiso TShock. Cualquier jugador conectado puede ejecutar comandos Mimic sobre su propio personaje; no necesita `mimic.use`, rango administrativo ni `/sudo`.

Comandos principales:
- `/mimic slime azul` — solicita la transformación en Slime Azul.
- `/mimic transformar <especie>`
- `/mimic especies`
- `/mimic revertir`
- `/mimic estado`
- `/mimic energia`

## Compilación

Requiere .NET 9 SDK y una instalación local de TShock 6.2.1. Define `TSHOCK_DIR` con la ruta raíz de TShock.

```bash
dotnet build src/Mimic.csproj -c Release -p:TSHOCK_DIR="/ruta/a/TShock"
```

## Slime Azul — controles y combate autónomo

Mientras exista una sesión Slime activa, el controlador intenta ejecutar automáticamente las habilidades:
- **Esfera gelatinosa:** busca al enemigo hostil más cercano dentro del alcance y dispara al cumplirse su cooldown.
- **Ráfaga de espinas:** se activa automáticamente cuando un enemigo entra en proximidad.
- **Impacto gelatinoso:** se activa al detectar el aterrizaje después de un salto/caída, si el cooldown está listo.

No se requieren comandos de habilidad. Los comandos de transformación y reversión permanecen disponibles.

## Limitación visual conocida

El núcleo de transformación aún utiliza `DeferredVisualAdapter`, cuyo estado `IsReady` es `false`. Por tanto, la solicitud de transformación se rechazará de forma segura y no cambiará la apariencia del jugador hasta que exista un adaptador visual real. El proxy NPC, el ocultamiento del avatar original y la sincronización con clientes vanilla/Android requieren implementación y pruebas en servidor; esta rama no afirma que esa parte esté resuelta.
