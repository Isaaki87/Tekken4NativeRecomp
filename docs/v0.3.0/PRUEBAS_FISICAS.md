# Pruebas físicas de la v0.3.0

Dos equipos: **ROG Ally X** y **un segundo PC** sin herramientas de desarrollo. Unos 45 minutos en cada uno. Sirve el paquete de ensayo.
Apunta Sí o No y, al terminar, genera el informe en Sistema → Diagnóstico.

## 1. Instalación (los dos equipos)

| # | Qué hacer | Qué debe pasar |
|---|---|---|
| 1 | Extraer el ZIP en una carpeta nueva y abrir `Tekken4Launcher.exe` | Se abre. Apunta si SmartScreen o el antivirus avisan. Si falta Visual C++, lo dice y «Descargar de Microsoft» abre la descarga; al volver, sigue sin reiniciar |
| 2 | Elegir tu ISO | La comprueba y empieza a crear el motor sin pedir programas |
| 3 | Pulsar «Detener por ahora» a la mitad y volver a abrir | Continúa donde estaba. Apunta el tiempo total |
| 4 | Mirar Gráficos antes de tocar nada | DirectX 11, x1, bilineal, salida automática, 4:3, 60 Hz, VSync, pantalla completa; trucos apagados |

## 2. Juego

| # | Qué hacer | Qué debe pasar |
|---|---|---|
| 5 | Jugar 20 minutos seguidos de Arcade | Fluido, sin cortes de sonido ni parones |
| 6 | Escuchar con auriculares menús, voces y golpes | Sin chasquidos ni retraso |
| 7 | F11 dos veces, Alt+Tab y volver | Sin pantalla negra ni sonido perdido |
| 8 | Mando: menús, combate, desconectar y volver a conectar | Responde y se recupera |
| 9 | Guardar, cerrar y abrir de nuevo | La partida sigue ahí |
| 10 | 16:9 en Aeropuerto, Centro comercial y Shinjuku | El público no aparece ni desaparece en los lados |
| 11 | Tekken Force en 16:9 | La barra de vida encaja en su marco |
| 12 | DirectX 12 y Vulkan, un combate con cada uno | Misma imagen y misma fluidez |
| 13 | Volver al perfil Original | Vuelven los valores del punto 4 |

## 3. Solo en la Ally X

| # | Qué hacer | Qué debe pasar |
|---|---|---|
| 14 | Crear el motor con batería | Termina. Apunta tiempo y si se calienta mucho |
| 15 | 10 minutos en 13 W y 10 en 17 W | Apunta si se mantiene a 60 |
| 16 | Suspender durante una partida y reanudar | El juego sigue |
| 17 | Launcher completo con los mandos de la consola | Todo legible y alcanzable |

## 4. Solo en el segundo PC

| # | Qué hacer | Qué debe pasar |
|---|---|---|
| 18 | Sin Visual Studio, LLVM ni Python instalados, crear el motor | El launcher lo acepta: es el mismo hash |
| 19 | Si tiene gráfica AMD o Intel, repetir el punto 12 | Misma imagen |
| 20 | Con datos de una v0.2.0 en ese PC | Se conservan ajustes y tarjeta |

**Para publicar** tienen que salir bien los puntos 1 a 11, 13, 17 y 18. El resto se puede publicar como limitación conocida.
