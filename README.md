# Escape the Backrooms LAN

Juega a **Escape the Backrooms** con tus amigos por la red de casa o por una VPN (ZeroTier, Tailscale o Radmin VPN), sin
pasar por el multijugador en línea del juego. Añade un panel al menú principal para crear una sala o entrar con una
dirección IP. Para PC con Windows, hasta 4 jugadores.

### [Descargar el instalador](https://github.com/StevenCarrilloLoor/juego-backrooms-lan/releases/latest/download/Escape-LAN-Instalar.exe)

Para Windows 10 y 11 y el juego de Steam. Es un solo archivo de 7 MB: se descarga, se abre y listo. Este enlace baja siempre la última
versión. No uses el botón verde *Code*: baja el código, no el instalador.

![El instalador cuando ya está todo listo: «Listo para jugar», el botón «Iniciar el juego» y los pasos para jugar juntos](docs/instalador.png)

**Solo añade archivos: no reemplaza ninguno del juego** ni toca tus partidas, y se quita con un botón. Si ya usas otros mods de
UE4SS, lo único que cambia es su lista (`mods.txt`): añade una línea y guarda antes una copia.

| Versión del juego (Steam) | Versión del mod con la que se probó |
|---|---|
| 1.6.0 (5424), la de diciembre de 2026 | 0.3.1 |
| 1.4.0 (4051) | 0.3.0 |

## Instalar

Lo hace **cada jugador** en su PC. Todos necesitan el mod y la misma versión del juego.

1. **Descarga** `Escape-LAN-Instalar.exe` con el enlace de arriba. Si el navegador avisa de que no es una descarga habitual, abre el menú de
   esa descarga (los tres puntos) y elige **Conservar**. Si vuelve a preguntar, **Mostrar más** > **Conservar de todos modos**.
2. Cierra Escape the Backrooms.
3. **Abre el archivo.** No hay que descomprimir ni copiar nada, y no necesita internet. Si Windows dice «Windows protegió su PC», pulsa
   **Más información** y luego **Ejecutar de todas formas**: sale porque el programa no está firmado. Si en su lugar avisa de que no se
   puede comprobar el fabricante (o «editor»), pulsa **Ejecutar**.
4. Mira que la **Carpeta del juego** sea la tuya. Suele encontrarla sola; es la que contiene `Backrooms.exe`:

   ```
   C:\Program Files (x86)\Steam\steamapps\common\EscapeTheBackrooms
   ```

   Si no aparece: en Steam, clic derecho en el juego > **Administrar** > **Explorar archivos locales** (o **Ver archivos
   locales**). Copia esa ruta y pégala en la casilla, o búscala con **Elegir la carpeta…**.
5. Pulsa **Instalar el mod**. Al terminar dice «Listo para jugar». Si tu versión del juego no está entre las probadas, te avisa y tú decides.

Ese mismo archivo sirve después para reparar o quitar el mod: guárdalo, o vuelve a descargarlo cuando haga falta.

Así queda el juego (lo nuevo, marcado con `+`):

```
EscapeTheBackrooms\
├─ Backrooms.exe
├─ EscapeTheBackrooms\
│  └─ Binaries\
│     └─ Win64\
│        ├─ Backrooms-Win64-Shipping.exe
│        ├─ dwmapi.dll                      +  cargador de mods
│        └─ ue4ss\                          +
│           ├─ UE4SS.dll
│           ├─ UE4SS-settings.ini
│           ├─ LICENSE
│           ├─ ETBLAN-instalado.txt         lista de lo que puso el instalador
│           └─ Mods\
│              ├─ mods.txt                     lista de mods; contiene la línea «ETBLAN : 1»
│              ├─ shared\
│              └─ ETBLAN\                      este mod
└─ Respaldos-ETBLAN\                        +  copia de lo que se cambia en cada operación
```

<details>
<summary>Instalarlo a mano, sin el instalador</summary>

Solo si no usas otros mods de UE4SS. Si los usas, hazlo con el instalador: respeta los tuyos.

1. Descarga [`Escape-LAN-a-mano.zip`](https://github.com/StevenCarrilloLoor/juego-backrooms-lan/releases/latest/download/Escape-LAN-a-mano.zip), cierra el juego y descomprímelo (clic derecho > **Extraer todo**).
2. En Steam: clic derecho en el juego > **Administrar** > **Explorar archivos locales** (o **Ver archivos locales**). Se abre la carpeta del
   juego. Entra en `EscapeTheBackrooms`, luego en `Binaries` y luego en `Win64`.
3. Copia ahí **todo lo que hay dentro** de la carpeta `Copiar en Win64`: `dwmapi.dll` y la carpeta `ue4ss`. Tiene que quedar como en el
   dibujo de arriba, sin `ETBLAN-instalado.txt` ni `Respaldos-ETBLAN`, que son del instalador.
4. Abre el juego desde Steam.

Para quitarlo, mira «Quitar». El instalador también reconoce un mod copiado a mano.

</details>

## Comprobar que funciona

Abre el juego. En el menú principal, a la derecha, sale el panel **JUGAR POR LAN / VPN**, y abajo pone `Mod 0.3.1`.

![Menú principal del juego con el panel «Jugar por LAN / VPN» a la derecha](docs/panel.png)

En la imagen el puerto es 7799 porque es de una prueba; el normal es 7777.

Si el juego enseña antes un aviso o su contrato de licencia, ciérralo primero: tapa el panel.

## Jugar

1. Todos se conectan a la misma red: la de casa o la misma VPN.
2. **Quien crea la sala** pulsa **CREAR SALA LAN** (F7) y pasa su dirección a los demás. El botón **Ver mi dirección** del
   instalador la enseña: pulsa **Copiar** en la red que compartes con ellos. Sin el instalador, mírala en la ventana de tu VPN: es la dirección
   de tu PC en esa red. Si Windows pregunta si permites el juego en la red, marca las redes privadas y las públicas.
3. **Los demás** escriben esa dirección, por ejemplo `10.147.20.5`, y pulsan **UNIRSE POR IP** (F8).
4. En la sala, los que entraron pulsan **Ready up** (**Preparado**). Quien la creó elige su partida, o crea una nueva con un
   nombre, y pulsa **Start game** (**Empezar partida**).

Quien se salga puede volver a entrar en la partida en curso con la misma dirección.

- `127.0.0.1` es siempre tu propio PC: no sirve para tus amigos.
- El mod acepta direcciones de red local, ZeroTier, Tailscale y Radmin VPN. Las de Hamachi (`25.x.x.x`), no.
- La sala usa el puerto UDP 7777. Quien la crea puede cambiarlo en `ue4ss\Mods\ETBLAN\config.txt` (línea `puerto=7777`, entre 1024 y
  65535) y volver a abrir el juego. Entonces los demás escriben `dirección:puerto`, por ejemplo `10.147.20.5:7800`.

## Si algo falla

| Qué pasa | Qué hacer |
|---|---|
| No sale el panel | Abre el instalador: si falta algo, lo dice y lo arregla el botón **Reparar**. Si vuelve a pasar, puede que el antivirus haya quitado `dwmapi.dll` o `UE4SS.dll`: en **Seguridad de Windows** > **Protección contra virus y amenazas** > **Historial de protección**, busca esos nombres, elige **Acciones** > **Restaurar** y pulsa **Reparar**. Hazlo solo si el mod te lo pasó alguien de confianza. Si dice «El mod está desactivado», pulsa **Activar el mod**. Si dice «Listo para jugar», cierra los avisos del juego y vuelve al menú principal; si sigue sin salir, entra en **Ver detalles**, pulsa **Copiar los detalles** y envíaselos a quien te pasó el mod |
| El juego no abre después de instalar, o tras una actualización del juego | Pulsa **Desinstalar**; si te pregunta por el cargador de mods, marca que también se quite. Si entonces abre, espera a una versión del mod para tu versión del juego. Si sigue sin abrir, saca `dwmapi.dll` de `EscapeTheBackrooms\Binaries\Win64` y guárdalo en otro sitio: así el juego abre sin ningún mod. Como último paso, en Steam: clic derecho en el juego > **Propiedades** > **Archivos instalados** > **Verificar integridad** |
| Un botón del panel no responde | Cierra primero cualquier aviso del juego y pulsa otra vez, o usa F7 y F8 |
| Windows no deja abrir el instalador de ninguna forma | Es el Control inteligente de aplicaciones de Windows 11, que bloquea programas sin firma. Puedes probar a instalarlo a mano (arriba), pero no está comprobado: también puede bloquear los archivos del mod |
| «Hay un archivo bloqueado» | Está abierto en otro programa o marcado como «Solo lectura». Ciérralo, o quita esa marca en **Propiedades**, y repite. No se ha cambiado nada |
| «No se pudo terminar» | Windows no dejó escribir en la carpeta del juego, y quedó como estaba. Cierra Steam y repite. Si sigue igual, puede ser tu antivirus: permite `Escape-LAN-Instalar.exe` en él. Para pedir ayuda, pulsa **Ver detalles** y luego **Copiar los detalles** |
| «Quedó a medias» | Windows no dejó terminar ni devolver algún archivo. Reinicia el PC, abre el instalador y repite. La copia de lo anterior está en la carpeta `Respaldos-ETBLAN` del juego |
| «Tus mods están en otra carpeta» | Tu `UE4SS-settings.ini` manda los mods a otro sitio y este no se cargaría. Si no usas otros mods, borra ese valor (`ModsFolderPath` o `ControllingModsTxt`), guarda el archivo y pulsa **Comprobar de nuevo** |
| «Ya usas otro cargador de mods» | Ya hay un `dwmapi.dll` o un UE4SS distinto. El instalador no lo toca. Si no usas otros mods, saca de `Binaries\Win64` lo que haya de esta lista: `dwmapi.dll`, `UE4SS.dll`, `override.txt` y la carpeta `ue4ss`; guárdalo en otro sitio y vuelve a instalar. Si los usas, no instales este encima |
| «Esa no es la carpeta» | Elige la que contiene `Backrooms.exe` (paso 4) |
| «No se abrió la sala…» | Otro programa usa el puerto UDP 7777, a menudo otro servidor de juegos. Ciérralo o cambia el puerto |
| Un amigo no puede entrar | La sala debe estar creada antes. Revisen la dirección, que los dos estén en la misma VPN y que el juego sea de la misma versión. Si todo eso está bien, falta el permiso del cortafuegos en el PC de quien crea la sala (abajo) |
| Faltan nombres en la lista de la sala | La lista usa datos del servicio en línea. Los jugadores sí están conectados |

**Permitir el juego en el cortafuegos**, en el PC de quien crea la sala. Windows suele preguntarlo la primera vez; si no salió la
pregunta o se cerró, no vuelve a salir:

1. En el menú Inicio, escribe **Permitir una aplicación a través de Firewall de Windows** y ábrelo.
2. Pulsa **Cambiar la configuración**. Si el juego está en la lista, marca su casilla y las de **Privada** y **Pública**: Windows suele
   tratar las VPN como redes públicas.
3. Si no está: **Permitir otra aplicación…** > **Examinar…** y elige `Backrooms-Win64-Shipping.exe`, en
   `EscapeTheBackrooms\EscapeTheBackrooms\Binaries\Win64`.

No hace falta apagar el cortafuegos ni abrir puertos del router.

## Actualizar

Descarga el instalador otra vez con el enlace de arriba, cierra el juego, ábrelo y pulsa **Actualizar a la 0.3.1**. Vale para la 0.3.0 y no hace
falta desinstalar antes. Se cambia el mod, se conservan `config.txt` y `UE4SS-settings.ini`, y queda una copia de lo anterior
en `Respaldos-ETBLAN`. Conviene que todos tengan la misma versión.

## Quitar

Con el juego cerrado, abre el instalador. Abajo a la derecha están:

- **Desactivar el mod**: el juego abre sin el panel, pero el mod sigue instalado. Se vuelve a poner con **Activar el mod**.
- **Desinstalar**: quita el mod, y también el cargador si lo puso este instalador y no tienes otros mods. Si no sabe quién lo puso,
  te pregunta. Lo quitado queda en `Respaldos-ETBLAN`, que puedes borrar cuando quieras.

Las dos funcionan aunque el juego se haya actualizado. A mano, con el juego cerrado y dentro de
`EscapeTheBackrooms\Binaries\Win64`:

- Si no tienes otros mods, borra `dwmapi.dll` y la carpeta `ue4ss`.
- Si los tienes, borra solo `ue4ss\Mods\ETBLAN` y la línea `ETBLAN : 1` de `ue4ss\Mods\mods.txt`.

## Qué está probado y qué no

Probado con el juego 1.6.0 en un PC con dos copias: instalar, crear sala, entrar, pasar de la sala al nivel, salir, volver a entrar
y desinstalar. **Sin probar:** desde otro PC a través de una VPN, con 3 o 4 jugadores, todos los niveles, la voz y los logros.
No hay juego cruzado con consolas.

## Para quien quiera compilarlo

Hace falta Windows y el SDK de .NET 9 (solo para compilar: el instalador usa .NET Framework 4.8, que ya viene con Windows). Descarga
`UE4SS_v1.3.0.zip` del cargador (enlace en Créditos), extráelo en `investigacion\loader` y, con el juego cerrado, ejecuta en esta carpeta:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

Compila el instalador, pasa sus autopruebas y deja en una carpeta los dos archivos que se reparten: `Escape-LAN-Instalar.exe` y
`Escape-LAN-a-mano.zip`. El mod es `src\ETBLAN\Scripts\main.lua`; el instalador, `src\Launcher`.

## Créditos

Cargador [UE4SS-ETB 1.3.0](https://github.com/EscapeTheBackroomsCommunity/UE4SS/releases/tag/1.3.0), con licencia MIT
(se instala como `ue4ss\LICENSE`). Letra de los títulos del instalador: [Barlow Condensed](https://github.com/jpt/barlow), con licencia
OFL ([`LICENCIA-Barlow.txt`](src/Launcher/Recursos/LICENCIA-Barlow.txt)). Mod no oficial, sin relación con los autores del juego.
