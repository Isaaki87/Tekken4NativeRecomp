# La clave oficial de Tekken 4 Native Recomp

La clave demuestra que una actualización es tuya. Solo la creas tú, una vez, en tu PC. **Nadie más debe verla: tampoco Claude, ni un
chat, ni GitHub.** Ni la clave ni su contraseña hacen falta para nada fuera de tu ordenador.

Son dos cosas distintas:

- **Clave privada**: el archivo `tekken4.key`, protegido con tu contraseña. Es secreta.
- **Clave pública**: una línea de unas 90 letras y números, la que muestra el programa al crearla. Se puede enseñar a cualquiera y va dentro del launcher.

## 1. Crear la clave (una sola vez)

Abre PowerShell en la carpeta del proyecto y compila el programa de firma:

```powershell
python tools/build_updater.py --sign
```

Conecta una memoria USB (en el ejemplo, `E:`) y crea la clave en ella:

```powershell
build\ironupdater\IronSign.exe keygen E:\tekken4.key
```

Te pide una contraseña. Escribe una larga que no uses en otro sitio y apúntala en papel o en tu gestor de contraseñas. No se puede recuperar.
Al terminar muestra la **clave pública**: cópiala.

### Una clave de reserva (recomendado)

Crea ahora también una segunda clave, con otra contraseña y en otra memoria USB:

```powershell
build\ironupdater\IronSign.exe keygen F:\tekken4-reserva.key
```

No la uses. Si un día pierdes la primera, firmas con esta y nadie tiene que reinstalar nada. Tiene que estar en el launcher **desde la
v0.3.0**: después ya no se puede añadir sin la primera.

## 2. Hacer una segunda copia

Copia `tekken4.key` a otra memoria USB y guárdala en otro lugar. Comprueba que las dos copias funcionan; ambas deben mostrar la misma línea:

```powershell
build\ironupdater\IronSign.exe public E:\tekken4.key
```

No la guardes en la carpeta del proyecto, en OneDrive, en el correo ni en GitHub.

## 3. Poner la clave pública en el proyecto

En `ironupdater/product.json`, entre los corchetes de `"keys"`:

```json
"keys": ["CLAVE_PÚBLICA_OFICIAL", "CLAVE_PÚBLICA_DE_RESERVA"],
```

Esto es lo único que puedes pasarle a Claude: la clave **pública**. Después hay que volver a compilar launcher y actualizador.

## 4. Firmar cada versión

Con el ZIP público ya montado y la memoria conectada (te pedirá la contraseña a ti, en tu ventana):

```powershell
python tools/make_update.py --zip build\package\Tekken4NativeRecomp-v0.3.0-win64.zip --key E:\tekken4.key --notes docs\v0.3.0\notas.json --recipe build\ironbuilder\update-recipe.json
```

Comprueba la firma antes de subir nada:

```powershell
build\ironupdater\IronSign.exe verify CLAVE_PÚBLICA_OFICIAL build\package\update.json
```

Salen `update.json` y `update.json.sig`. A la release se suben esos dos archivos y el ZIP. **Nunca `tekken4.key`.**

## Si algo va mal

- **Pierdes la clave oficial y tienes la de reserva**: firma con la de reserva una versión que lleve en `keys` la reserva y una clave nueva.
- **Pierdes las dos claves**: no se puede firmar para los launchers ya instalados. Habría que publicar otra versión con
  una clave nueva, que cada jugador instalaría a mano.
- **Crees que alguien la ha copiado**: publica cuanto antes una versión firmada con la **reserva** y que ya no lleve la clave copiada en `keys`.
  Protege tu cuenta de GitHub (contraseña y dos pasos): sin ella, quien tenga la clave no puede publicar en tu página. Avisa en el proyecto:
  quien no actualice seguirá aceptando la clave copiada.
- **Quieres cambiarla sin prisa**: publica primero una versión que lleve las dos claves públicas en `keys`, y la siguiente fírmala con la nueva.
