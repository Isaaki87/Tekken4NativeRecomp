# IronGS Core: colisión de claves de textura (hallada en F3, pendiente de llevar a Core)

**Dónde.** `src/core2/core2_renderer.cpp` de IronGS Core b57fd34: `HashBlock` (un bloque del GS, 256 bytes) y
`HashUploadBytes` (los bytes de una subida). El repositorio independiente **no se ha modificado**.

**Qué pasa.** Las dos usan cuatro carriles de 64 bits con `lane[l] = (lane[l] ^ w[l]) * P0`. `P0` es impar, así que un cambio
solo en el bit 63 de una palabra sale de la multiplicación solo en el bit 63 del carril. Un segundo cambio igual en el mismo
carril (32 bytes después) lo anula: dos contenidos distintos dan **la misma clave**, sin azar.

**Ejemplo mínimo.** Un bloque a cero, y el mismo con el bit 7 de los bytes 7 y 39 a uno. En una textura de 32 bits son dos
píxeles cuyo alfa pasa de 0 a 128, valores corrientes en PS2.

**Consecuencia.** La caché puede dar por igual una textura o una subida que ha cambiado y dibujar la anterior. No se ha visto en
Tekken 4 en ninguna escena probada; es un riesgo, no un defecto observado.

**Corrección aplicada en la copia de Tekken 4** (submódulo `irongs`), en los dos bucles:

```cpp
lane[l] = (lane[l] ^ w[l]) * P0;
lane[l] ^= lane[l] >> 32;   // el bit alto llega a los bajos antes de la siguiente multiplicación
```

**Para integrarla en Core.** Aplicar la línea en ambas funciones; añadir como prueba de regresión el ejemplo de arriba y su
variante en cada carril; cambiar la versión de cualquier clave que se guarde en disco (las de texturas no se guardan hoy); medir
de nuevo el coste en Tekken 5 y Tekken Tag, que usan el mismo código, y comprobar que sus imágenes no cambian.

**Prueba.** `build/renacimiento_f3/sello_f3/scripts/resumen.cpp`: «antes: bloque IGUALES, subida IGUALES; ahora: bloque
distintos, subida distintos».
