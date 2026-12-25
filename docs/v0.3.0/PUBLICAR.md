# Publicar la v0.3.0 y retirar los paquetes antiguos

El propietario autorizó el 2026-12-25 los pasos 2, 7, 8 y 9, a condición de resolver antes las claves y las pruebas físicas. Los del apartado C
siguen necesitando otra autorización expresa: **[OK]**.

**v0.3.0 (2026-12-25):** el propietario autorizó publicarla sin claves y con las pruebas físicas pendientes. Se monta con
`make_package.py --public --no-updates`, sin `update.json`. No se podrá actualizar sola: la primera versión con clave se instala a mano.
Los pasos 1, 3 y 5 quedan para esa versión.

## A. Preparar

1. Clave oficial y clave de reserva: `docs/CLAVE_OFICIAL.md`. Las dos claves públicas en `ironupdater/product.json`.
2. **[OK]** Guardar los cambios en commits, primero los de IronGS y después los del proyecto con el submódulo apuntando a ellos. El motor
   certificado sale de `irongs` `b57fd34` más cambios sin guardar: sin ese commit, las fuentes publicadas no darían el motor publicado.
3. Con las claves cambian launcher y actualizador, no el motor. Compilar, repetir `--ui-test`, la auditoría del ZIP y una instalación limpia.
4. `make_package.py --public` (se niega si falta la clave o si hay algo del juego). Apuntar los hashes en `RELEASE_NOTES.md`.
5. El propietario firma en su propia ventana con `make_update.py`. Comprobar `IronSign verify`.
6. ZIP de fuentes, con IronGS dentro: `tools/make_source.py --version 0.3.0 --rev v0.3.0`. Se niega si hay `generated/`, `cache/`, ISO, ELF o claves.

## B. Publicar

7. **[OK]** Push y tag `v0.3.0`.
8. **[OK]** Crear la release como **borrador** con ZIP, `update.json`, `update.json.sig` y fuentes. Descargarlos, comparar los hashes e instalar.
9. **[OK]** Publicar. Comprobar que la v0.3.0 dice que está al día y que RecompLauncher ofrece el paquete nuevo.

## C. Retirar los paquetes antiguos

Los ZIP `win64` de v0.1.0, v0.1.1 y v0.2.0 llevan dentro el motor con código traducido del juego. Se retiran **después** de publicar la v0.3.0,
para que nadie se quede sin versión.

| Release | Se retira | Se queda |
|---|---|---|
| v0.1.0 | `…-v0.1.0-win64.zip` | tag, notas, fuentes |
| v0.1.1 | `…-v0.1.1-win64.zip` y su `.sha256` | tag, notas, fuentes |
| v0.2.0 | `…-v0.2.0-win64.zip` y su `.sha256` | tag, notas, fuentes |

10. Descargar de GitHub una copia privada de esos archivos y comprobar sus hashes. El de la v0.1.0 (`f721f8eb…`) **no** es el que hay en `build/package` (`6b20b39b…`).
11. Revisar que los tres ZIP de fuentes no llevan código traducido antes de decidir que se quedan.
12. **[OK]** Añadir arriba de cada nota: «El paquete de esta versión se ha retirado. Usa la v0.3.0, que crea el motor en tu PC».
13. **[OK]** Borrar los archivos `win64`. Los enlaces directos dejarán de funcionar y no se puede deshacer: solo se podrían volver a subir.
14. Actualizar `README.md` y la ficha de RecompLauncher.

Límites: los launchers v0.1.x y v0.2.0 no tienen actualizador y no avisarán a nadie. Las copias ya descargadas no se pueden retirar.
Si la v0.3.0 tuviera un fallo grave, se publica una 0.3.1; no se reponen los paquetes antiguos.
