# IronUpdater 2

Actualizador independiente para Native Recomp. No sabe nada del juego: lo propio del producto está en `product.json`, que se
compila dentro. MIT. C# 5, .NET Framework 4.8 (incluido en Windows). Procede del IronUpdater de Tekken Tag Native Recomp.

| Archivo | Qué es |
|---|---|
| `Core.cs` | Versiones, firma, consulta a GitHub, descarga, comprobación, transacción. El launcher compila este mismo archivo para buscar versiones |
| `App.cs` | Ventana (teclado y mando), copia de sí mismo a `.ironupdater\run` y órdenes |
| `Texts.cs` | Textos en cinco idiomas |
| `product.json` | Repositorio, nombre del paquete, claves públicas, carpetas del usuario, contenidos prohibidos |
| `IronSign.cs` | Herramienta de firma de quien publica. No se distribuye |

## Orden de confianza

1. `update.json.sig`: firma ECDSA P-256/SHA-256 de `update.json`. Sin firma válida no se lee nada más.
2. `update.json` da el tamaño y el SHA-256 del ZIP, el SHA-256 del `manifest.json` interior y los de los archivos que se crean en local.
3. `manifest.json` da el tamaño y el SHA-256 de cada archivo. No puede faltar ni sobrar ninguno.

Lo que GitHub dice sin firma (nombres, notas, sumas) no prueba nada.

## Transacción

Todo ocurre en `<instalación>\.ironupdater`: se descarga, se comprueba y se extrae en `new`; se escribe `journal.json`; por cada archivo se
guarda copia en `old` y se sustituye con un solo cambio de nombre; se ejecuta `<launcher> --self-check`; se acepta. Cualquier fallo o corte
deshace lo hecho, también si se corta mientras se deshace. La copia queda en `previous` para poder volver.

## Archivos que se crean en el equipo del usuario

`never` en `product.json` nombra los que un paquete no puede traer (`engine/t4native.exe`: lleva código traducido del juego). `build` en
`update.json` dice qué programa del paquete los crea desde el disco del usuario (`{disc}`, `{work}`, `{out}`, y `{cache}`, que se conserva entre versiones; progreso con `PROGRESS n`).
Se crean antes de tocar la instalación y solo valen si su SHA-256 es el firmado. Si el instalado ya es el mismo, no se vuelve a crear.

## Clave oficial

Paso a paso en `docs/CLAVE_OFICIAL.md`. Con `keys` vacío, el launcher no busca nada ni se conecta.

## Publicar

```
python tools/make_builder.py
python tools/make_package.py --public --version X.Y.Z --builder build/ironbuilder ...
python tools/make_update.py --zip <ZIP> --key <clave> --notes notas.json --recipe build/ironbuilder/update-recipe.json
```

La release lleva el ZIP, `update.json` y `update.json.sig`. El nombre de la etiqueta es `vX.Y.Z`.

## Usarlo en otro proyecto

Cambiar `product.json`; que el paquete tenga `manifest.json` (`version`, `files{size,sha256}`), el launcher y `IronUpdater.exe`; que el launcher
responda 0 a la orden `health` sin tocar datos del usuario; y que al abrirse llame a `Updates.AtStart` (ver `launcher/Update.cs`).

## Pruebas

`tools/build_updater.py --lab` compila la variante que admite un servidor local y fallos provocados. Las herramientas de empaquetado la rechazan.
