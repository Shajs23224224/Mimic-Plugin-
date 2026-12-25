# Fase 6 — Adaptador visual Slime y acceso de jugador

## Problemas corregidos
- El adaptador anterior declaraba `IsReady = false` y rechazaba todas las transformaciones.
- El comando se registraba con `mimic.use`, un permiso que podía no estar asignado al grupo normal del jugador.

## Implementación
- Crea un NPC Blue Slime amistoso como proxy visual server-side.
- Mantiene al proxy alineado con la posición y velocidad del jugador.
- Aplica invisibilidad al avatar original mientras la transformación está activa.
- Sincroniza el NPC periódicamente con clientes vanilla.
- Al revertir, morir o desconectarse, elimina el proxy y restaura la invisibilidad previa.
- Registra `/mimic` sin permiso administrativo: no requiere `/sudo`.

## Pruebas obligatorias antes de fusionar
1. Compilar Release contra TShock 6.2.1 / Terraria 1.4.5.8.
2. Transformar y revertir desde una cuenta normal, sin permisos administrativos.
3. Verificar la representación en Android y en un segundo cliente vanilla.
4. Confirmar que el jugador original no se ve detrás del proxy.
5. Verificar que el NPC desaparece al revertir, morir, desconectarse o reiniciar el plugin.
6. Confirmar que una invisibilidad previa del jugador se restaura correctamente.

## Límites conocidos
El proxy usa la apariencia estándar de Blue Slime; no es una sustitución de textura del sprite del jugador. Las deformaciones squash/stretch todavía no se representan gráficamente. Esta fase no debe considerarse validada hasta superar las pruebas de servidor.
