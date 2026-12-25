# IronCheats en Tekken 4 Native Recomp (v0.3.0 F4)

Solo para el disco PAL SCES-50878. Todo está desactivado por defecto.

| | Temporal | Permanente |
|---|---|---|
| Qué es | Un interruptor de `ironcheats.ini` | Una orden que cambia la partida guardada |
| Cuándo actúa | Mientras el juego está abierto | Con el juego cerrado |
| Tarjeta | **No se escribe en toda la sesión** | Se copia antes, se comprueba y se cambia solo el bloque de progreso |
| Se deshace | Apagándolo y volviendo a abrir el juego | Restaurando la copia |

## Archivo `ironcheats.ini`

Junto a `t4native.ini` (o el que diga `T4_CHEATS`; `T4_CHEATS=none` no usa ninguno). Se lee al arrancar.

```
enabled = 0      # interruptor general: con 0 no actúa ninguno
life = 0         # vida infinita (solo la persona que juega; con dos, solo el jugador 1)
force_life = 0   # vida infinita en Tekken Force
time = 0         # reloj del combate y de Tekken Force parado
characters = 0   # los nueve personajes ocultos, elegibles
costumes = 0     # los trajes extra, elegibles
theater = 0      # modo Theater y sus vídeos (los de personajes ocultos necesitan también characters)
stages = 0       # los dos escenarios que se ganan
```

Un valor que no se entiende se ignora y queda apagado. Con algún truco activo, el juego cree que guarda y puede volver a
cargar lo guardado en esa sesión, pero el archivo de la tarjeta no cambia. El título de la ventana lo indica.

## Interfaz para el launcher (F5)

`T4_CHEATS_DO=<orden>` con la línea de órdenes habitual (`<elf> --memcard <tarjeta> --window`): el motor cumple la orden y
termina sin abrir ventana ni leer el disco. Responde en JSON UTF-8 en `T4_CHEATS_OUT=<archivo>` o por la salida estándar.

| Orden | Hace |
|---|---|
| `status` | Solo consulta |
| `set:enabled=1,life=1` | Cambia interruptores en `ironcheats.ini` (todos o ninguno) |
| `unlock:characters,costumes,theater,stages` o `unlock:all` | Desbloqueo permanente, con copia previa |
| `backup` | Copia comprobada de la tarjeta |
| `restore:<copia>` | Anota la restauración; se hace al abrir el juego la próxima vez, guardando también la tarjeta sustituida |
| `cancel-restore` | La anula |

Código de salida: 0 hecho, 1 rechazado, 2 orden no entendida. Campos: `ok`, `code`, `error`, `copy`, `enabled`, `temporary[]`
(`id`, `on`, `label{es,en}`, `help{es,en}`), `permanent[]` (`id`, `done`, `label`), `card{path,save,message}`, `copies[]`,
`restore_pending`. `code`: `ok`, `already`, `bad_card`, `no_save`, `bad_save`, `no_copy`, `bad_copy`, `in_use`,
`restore_pending`, `write_failed`, `bad_value`, `bad_order`. El launcher debe decidir por `code`, no por el texto.

Las copias están en `ironcheats/`, junto a la tarjeta, aparte de las del launcher (`backups/`, que borra las antiguas).
Nadie las borra solas.

## Código

- `native/ironcheats/core/`: valores, archivo y SaveGuard, de Tekken 5 Native Recomp (mismo autor y licencia).
- `native/ironcheats/t4_cheats.*`: direcciones y puntos de Tekken 4, y las órdenes. `t4_save.*`: la partida en la tarjeta.
- `games/tekken4/probes.txt`: los nueve puntos. `patches/ps2-web-recomp/0020`: permiso para escribir la tarjeta.
- `tests/ironcheats/ironcheats_test.cpp`: pruebas sin el juego.
