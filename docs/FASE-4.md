# Fase 4 — Clonación, reproducción y energía gelatinosa

## Alcance implementado

- Núcleo Gelatinoso por jugador con reserva inicial de 100 unidades, máximo configurable y regeneración pasiva de 4 unidades por segundo.
- Consumo de energía para las habilidades autónomas/manuales, la división celular y la creación de clones visuales.
- División celular con coste, enfriamiento y límite de clones por propietario.
- Clones de combate como NPC Slime Azul administrados por el servidor, con vida propia, persecución, ataques y duración limitada.
- Clones visuales como NPC Slime Azul amistosos que siguen al propietario.
- Limpieza de clones al revertir, morir, desconectarse o descargar el plugin.
- Reembolso de energía si no existe un espacio NPC libre para crear el clon.

## Comandos

- `/mimic energia`: consulta la reserva y el número de clones.
- `/mimic dividir`: crea un clon de combate.
- `/mimic clon visual`: crea un clon visual seguidor.

## Parámetros iniciales

| Parámetro | Valor |
|---|---:|
| Energía máxima/inicial | 100 |
| Regeneración pasiva | 4/s |
| Coste de división | 35 |
| Coste de clon visual | 15 |
| Coste por habilidad | 8 |
| Límite de clones por propietario | 4 |
| Enfriamiento de división | 15 s |
| Duración máxima de clones | 60 s |

## Límites conocidos / validación pendiente

- El Núcleo Gelatinoso es temporal por sesión en esta fase. La persistencia entre reinicios queda para la Fase 5.
- Los clones se representan mediante NPC Slime Azul del servidor. La representación exacta y la sincronización visual deben validarse en un servidor TShock 6.2.1 real y con cliente Android.
- La generación se inicia en 0; la propiedad de generación y el límite están modelados para ampliarse sin permitir recursión infinita.
- La compilación CI confirma compatibilidad de compilación, no reemplaza la prueba funcional dentro del servidor.
