# THE LAST NIGHT — La mansión Albarrán

Juego de terror en primera persona para Windows, hecho en Unity por **AXOLOTL**.

Hace veinte años que Tomás no pisa la mansión de su familia. Tenía doce cuando lo enviaron a un internado, la misma semana en que enterraron a su hermana Lucía. Esta mañana llegó una carta sin remitente, con letra de niña: *«Tomi, ven a casa. Te estoy esperando.»*

Esta noche Tomás vuelve a la mansión Albarrán: tiene que descubrir qué le pasó a Lucía y salir con vida. Algo vive en la casa con él.

> Contiene escenas de terror, violencia, sangre y sonidos intensos. Se recomienda jugar con audífonos.

---

## Índice

1. [Cómo jugar](#cómo-jugar)
2. [Requisitos](#requisitos)
3. [Funcionalidades](#funcionalidades)
4. [Idiomas](#idiomas)
4b. [Multijugador (en desarrollo)](#multijugador-en-desarrollo)
5. [Juego completo y demo](#juego-completo-y-demo)
6. [Abrir el proyecto en Unity](#abrir-el-proyecto-en-unity)
7. [Compilar](#compilar)
8. [Pruebas automáticas](#pruebas-automáticas)
9. [Cómo está hecho el contenido](#cómo-está-hecho-el-contenido)
10. [Estructura del repositorio](#estructura-del-repositorio)
11. [Créditos y licencias](#créditos-y-licencias)

---

## Cómo jugar

1. Descomprime el zip del juego (o del demo) en cualquier carpeta.
2. Abre `TheLastNight.exe` (o `TheLastNight_Demo.exe`).
3. Al iniciar aparece el aviso de audífonos; cualquier tecla lo cierra. En el menú elige **Nueva partida**.

Windows puede mostrar «Windows protegió tu PC» porque el ejecutable no está firmado: pulsa **Más información → Ejecutar de todas formas**.

### Controles (predeterminados)

Todas las teclas, salvo `Esc` y la rueda del ratón, se pueden cambiar en **Opciones → Controles**.

| Acción | Tecla |
|---|---|
| Moverse | `W` `A` `S` `D` |
| Mirar | Ratón |
| Correr (mantener) | `Shift izq.` |
| Agacharse (alternar / mantener) | `C` / `Ctrl izq.` |
| Saltar | `Espacio` |
| Interactuar: tomar, leer, abrir, esconderse | `E` |
| Usar el objeto elegido del inventario | `F` |
| Mirar la foto de Lucía | `Q` |
| Elegir espacio del inventario | `1` – `4` o rueda del ratón |
| Pausa / volver | `Esc` |

### Objetivo

- Busca los **recuerdos de Lucía** (brillan en **azul**). Cada uno cuenta parte de la historia… y despierta más a la criatura.
- Las **llaves** (**amarillo**) abren zonas nuevas de la casa.
- Los **documentos** (**naranja**) revelan la verdad completa.
- Lo que encuentras de ayuda (medicinas, velas, fotos de Lucía) brilla en **verde**.
- Escapa por la **reja del jardín**. Lo que hayas descubierto decide tu final.

La interfaz muestra siempre el objetivo actual; la primera vez que pasa algo importante aparece un consejo (se pueden desactivar en Opciones).

---

## Requisitos

| | Mínimo | Probado |
|---|---|---|
| Sistema | Windows 10/11 de 64 bits | Windows 11 |
| Procesador | 4 núcleos | AMD Ryzen 5 7530U |
| Gráficos | GPU con DirectX 11 o 12 (sirve una integrada moderna) | AMD Radeon Vega 7 integrada |
| Memoria | 8 GB de RAM | — |
| Espacio | 400 MB | El juego ocupa 362 MB (zip de ~200 MB) |
| Otros | Teclado y ratón · audífonos recomendados | — |

En el equipo de prueba, a 1080p con la calidad máxima: 65–75 fps en el jardín y 35–45 fps dentro de la casa. En **Opciones** se puede bajar la calidad y ajustar el brillo, la sensibilidad del ratón, el volumen y la pantalla completa.

Idioma: español. Plataforma: solo Windows.

---

## Funcionalidades

### La mansión
- Mansión victoriana de **4 niveles** (sótano, planta baja, primer piso y ático) con 43 habitaciones, jardín con reja, cementerio familiar y un mausoleo con subterráneo.
- 54 puertas que se abren alejándose de quien las empuja; algunas con llave (despacho, sótano, cuarto del niño, ático, reja de salida).
- 25 escondites (roperos y debajo de camas) desde los que se puede mirar alrededor.
- Sala de cámaras de seguridad (CCTV) en el sótano con monitores en vivo de otras partes de la casa.
- Iluminación de focos que fallan y parpadean, niebla y post-procesado (grano, aberración cromática, viñeteado).

### La criatura
- Máquina de estados con seis comportamientos: oculta, observando, acechando, siguiendo, persiguiendo y atacando.
- Usa la navegación de Unity (NavMesh) por toda la casa, abre puertas sin llave y se agacha en pasillos bajos.
- **Ve y oye**: correr hace ruido; agacharse, menos. Si te ve entrar a un escondite, te encuentra.
- Si la miras demasiado tiempo o te acercas, desaparece… o ataca, según el nivel de amenaza.
- **Muerte animada**: se alza frente a ti, su garra te atraviesa y te levanta, acerca su cara a la tuya con las fauces abiertas y muerde. Con sangre en pantalla, chorros por latido, charco en el suelo y el grito del protagonista.

### Amenaza
- Cada recuerdo recogido sube la **amenaza** (0 a 6): la criatura aparece más seguido, más cerca, persigue más rápido y la casa reacciona (portazos, luces que se apagan, ruidos).
- Al tomar un recuerdo la criatura grita por toda la casa y viene por ti poco después.
- Con los seis recuerdos empieza el **evento final**: media casa queda a oscuras.

### Cordura (en lugar de vida)
- La cordura (0–100) baja en la oscuridad, al ver a la criatura o estar cerca de ella y con los eventos de la casa; se recupera poco a poco en lugares iluminados o escondido.
- Cuatro etapas —estable, ansiedad, alteración, alucinación— con efectos crecientes: sonidos falsos, distorsión, portazos, apariciones falsas de la criatura.
- **Espejos**: mirarse demasiado en uno tiene consecuencias.
- Si llega a cero, la casa gana.

### Inventario y recursos
- Cuatro espacios. **Medicamento** (+30 de cordura), **vela** (llama en la mano: recupera poco a poco y reduce las pérdidas, también escondido) y **foto de Lucía** (+15 mientras la miras).
- **Caja musical**: recupera cordura mientras suena, pero la canción atrae a la criatura.

### Historia y finales
- 6 recuerdos y 8 documentos con texto e ilustración propia (todos los textos están en `Assets/Resources/Historia.json`).
- **Tres finales** según lo que descubras, más el final de muerte (atrapado o por locura).
- Introducción y finales escritos a máquina, con sonido de teclas.

### Sonido
- Pasos según lo que pisas (madera, piedra o pasto).
- Latido y estática que suben con el miedo; grito de la criatura con eco por toda la casa.
- Voz de Lucía en la casa y a través de la criatura: el código está listo, pero **por ahora ninguna versión trae voz** (se grabarán voces reales; ver [Créditos y licencias](#créditos-y-licencias)).
- Cualquier sonido puede reemplazarse con una grabación dejándola en `Assets/Resources/Sonidos/` con el nombre del sonido (`Grito.wav`, `PuertaAbrir.wav`…); si no hay grabación, el juego genera uno por código.

### Partida, menús y accesibilidad
- Guardado automático en cada avance (llave, recuerdo, documento, puerta abierta, inventario); **Continuar** retoma la partida.
- Menú principal sobre el jardín, pausa, opciones, controles reasignables, «Cómo jugar» y créditos.
- Aviso de audífonos y advertencia de contenido al abrir el juego.
- **Cuatro idiomas**: español, inglés, portugués (Brasil) y francés (ver [Idiomas](#idiomas)).

---

## Idiomas

El juego está en **español, English, Português y Français**. La primera vez elige el idioma del sistema (español, portugués o francés; cualquier otro, inglés) y se cambia en **Opciones → Idioma** (se recuerda). Con `-idioma en` (o `es`, `pt`, `fr`) al abrir el .exe se fuerza uno.

Todo texto que lee el jugador sale de `Assets/Scripts/Core/Loc.cs`, que lo busca en:

| Qué | Español | Otros idiomas |
|---|---|---|
| Interfaz (menús, avisos, consejos, HUD) | `Resources/Idiomas/es.txt` | `en.txt`, `pt.txt`, `fr.txt` |
| Historia (intro, recuerdos, documentos, finales) | `Resources/Historia.json` | `Historia_en.json`, `Historia_pt.json`, `Historia_fr.json` |
| Créditos | `Resources/Creditos.txt` | `Creditos_en.txt`, `Creditos_pt.txt`, `Creditos_fr.txt` |

Los archivos de interfaz tienen una línea `clave = texto` por texto; `{0}`, `{1}` los rellena el juego y `\n` es un salto de línea. Si a un idioma le falta una línea, se muestra la española. **Al cambiar un texto en español, cámbialo también en los otros tres** (créditos incluidos) y corre la prueba de idiomas.

Para agregar otro idioma: copiar `es.txt`, `Historia.json` y `Creditos.txt` con el sufijo nuevo, traducirlos y añadir el código y su nombre a `Loc.Codes` / `Loc.Names`.

No se traducen: las ilustraciones de los documentos (el periódico y las cartas tienen texto en español dibujado, pero su texto completo aparece traducido debajo) (las voces de Lucía todavía no existen en ninguna versión).

---

## Multijugador (en desarrollo)

Modo **cooperativo de 2 a 4 jugadores**, aparte del modo de un jugador (que no cambia): botón **Multijugador** en el menú principal, solo en el juego completo. Se trabaja en la rama `multijugador`; el plan completo está en el documento del equipo.

- **Fase 0 (lista):** registro de jugadores (`Players`), `Session` (en red, leer y pausar no detienen el mundo), un solo punto de interacción y la criatura elige objetivo entre los jugadores.
- **Fase 1 (lista):** el anfitrión crea una sala y comparte un código de 6 letras (Unity Relay con *Multiplayer Services*); los demás lo escriben en «Unirse con código». Cada jugador sigue usando su personaje de siempre y los demás lo ven como un avatar en red (`Resources/Red/Avatar`, hecho por `Editor/MultiplayerBuilder`). En esta fase la criatura no aparece y no se toca la partida guardada de un jugador.
- **Personaje:** el protagonista de Mixamo (`Assets/Models/Protagonista`, preparado por `Tools/Blender/mixamo_import.py`) con sus animaciones: quieto, caminar, correr, agachado y atrapado.
- **Fase 2 (lista):** la casa es una sola para todo el grupo (`Net/HouseSync`): puertas, llaves, recuerdos, documentos, recursos y caja musical. Quien usa algo le pide al anfitrión, que decide (el primero que toma una vela se la lleva) y avisa a todos; los demás ven «Jugador 2 encontró…». El progreso y la amenaza son del grupo. Esconderse, el inventario y volver a leer siguen siendo de cada uno.
- **Fase 3 (lista):** la criatura vive solo en el anfitrión (`Net/MonsterNet`): los invitados ven una copia que sigue su posición, animación, saltos y rugidos. Caza a cualquiera del grupo (`Monster/Prey`: el jugador local o el avatar de otro) y oye los ruidos de todos. Si atrapa a alguien (`Net/CoopCapture`), la víctima ve su muerte como jugando solo y los demás ven el ataque desde fuera; luego despierta encerrado en su celda bajo la cripta (4 celdas nuevas en `mansion_gen.py`, al oeste de la antesala) y la llave de esa celda aparece en algún lugar de la casa: quien la encuentra y abre la celda lo libera. Si atrapa a todos, termina la partida. Desmayarse por cordura también lleva a la celda. Con cada jugador la criatura es más agresiva (aparece N veces más seguido, persigue N veces más tiempo...) y más monstruosa (más grande, más oscura).
- **Fase 4 (lista):** cordura, inventario, alucinaciones y sustos son de cada jugador. La pausa en red abre el menú solo para quien la abre: la casa y la criatura siguen. La reja solo se abre con todos los que no están encerrados junto a ella; quien se queda en una celda recibe el final «Abandonado». El ataúd de Lucía termina la noche para todo el grupo. El anfitrión guarda el progreso del grupo (`Net/CoopSave`, archivo aparte del de un jugador) y «Continuar partida en grupo» empieza una sala desde ahí. Chat de voz por proximidad (`Net/VoiceChat`, Vivox): solo en salas por internet, se apaga en Opciones; la criatura oye a quien habla fuerte.
- **Siguiente:** pruebas con personas reales y balance (fase 5).

**Para jugar por internet** el proyecto debe estar vinculado a Unity Gaming Services (Unity: *Edit → Project Settings → Services*) con Relay y Lobby activados; sin eso, el juego avisa que el multijugador por internet no está activado.

**Prueba automática de red** (dos copias del juego en la misma computadora, conexión directa, sin internet):

```
TheLastNight.exe -pruebaRed anfitrion <carpeta>
TheLastNight.exe -pruebaRed invitado  <carpeta>
```

Cada una registra `[PruebaRed] PASS/FAIL` y `RESULTADO`, y guarda una captura de lo que ve. Un cuarto argumento elige el escenario: `base` (por omisión: conexión, casa compartida, criatura, celdas y rescate), `guardar` y luego `continuar` (partida en grupo guardada), `fase4` (pausa, reja y final «Abandonado»). Para una partida por red local sin internet: `-red directo <ip del anfitrión>`.

## Juego completo y demo

El mismo proyecto genera dos versiones:

| | Juego completo | Demo |
|---|---|---|
| Zonas | Toda la mansión | Planta baja, primer piso y jardín |
| Sótano, ático, subterráneo del mausoleo | Abiertos | Cerrados («Disponible en el juego completo») |
| Contenido | 6 recuerdos, 8 documentos, 3 finales | 4 recuerdos y 4 documentos |
| Final | Según lo descubierto | «FIN DE LA DEMO» al reunir todo, con invitación a comprar o donar |
| Voz de Lucía | No por ahora (se grabarán voces reales) | No (sus archivos ni siquiera se incluyen) |
| Ejecutable | `Builds/Windows/TheLastNight.exe` | `Builds/Demo/TheLastNight_Demo.exe` |

El demo se compila con el símbolo `TLN_DEMO` (ver `Assets/Scripts/Core/Edition.cs` y `DemoMode.cs`). Guarda su partida y sus opciones aparte del juego completo. El enlace de la tienda o de donaciones del final del demo se configura en `Edition.StoreUrl`.

---

## Abrir el proyecto en Unity

1. Instala **Unity 6000.6.0f1** desde Unity Hub (con el módulo *Windows Build Support (Mono)*).
2. Instala **Git LFS** antes de clonar (modelos, texturas, sonidos y fuentes van por LFS):
   ```
   git lfs install
   git clone https://github.com/ShadowFirmware/TheLastNight.git
   ```
3. En Unity Hub: **Add → Add project from disk** y elige la carpeta. La primera apertura tarda varios minutos (importa todo).
4. Abre la escena **`Assets/Scenes/Mansion.unity`** y pulsa **Play**.

Paquetes principales: Universal Render Pipeline 17.6, Input System 1.20 (el proyecto usa solo el nuevo sistema de entrada) y AI Navigation 2.0.

> El proyecto tiene desactivada la recarga de dominio al entrar en Play: las variables estáticas se conservan entre una prueba y otra dentro del editor.

### Menú *TheLastNight* del editor

| Opción | Qué hace |
|---|---|
| Armar escena Mansión | Reconstruye `Mansion.unity` desde el modelo exportado (puertas, llaves, objetos, escondites, NavMesh, sistemas, criatura, CCTV, espejos, barreras del demo). |
| Armar escena Casa | Escena antigua de prueba (casa pequeña). |
| Ajustar tamaño del monstruo | Aplica la escala del monstruo al prefab. |
| Compilar para Windows | Compila el juego completo. |
| Compilar DEMO para Windows | Compila el demo. |
| Prueba automática (Play Mode) | Recorre una partida completa y verifica todo (ver abajo). |
| Prueba automática de la DEMO (Play Mode) | Lo mismo para las reglas del demo. |
| Prueba de idiomas | Revisa las traducciones sin jugar (ver abajo). |

La escena **no se edita a mano**: se genera. Los cambios de distribución se hacen en Blender y se vuelve a armar la escena (ver [Cómo está hecho el contenido](#cómo-está-hecho-el-contenido)).

---

## Compilar

Desde el editor: **TheLastNight → Compilar para Windows** o **Compilar DEMO para Windows**.

Desde la línea de comandos (con Unity cerrado):

```
Unity.exe -batchmode -quit -projectPath . -executeMethod TheLastNight.EditorTools.BuildTools.BuildWindows
Unity.exe -batchmode -quit -projectPath . -executeMethod TheLastNight.EditorTools.BuildTools.BuildDemo
```

Cualquier cambio en `Assets` (textos, créditos, imágenes, sonidos) necesita volver a compilar para aparecer en el ejecutable.

**Para publicar**, comprime la carpeta de la compilación **sin** `*_BackUpThisFolder_ButDontShipItWithYourGame` (son símbolos de depuración, no son para los jugadores).

### Ícono y portada
`Assets/Art/Icono.png` (lo usa la compilación) y `Assets/Art/Portada.png` (1260×1000, portada para itch.io) se generan desde la escena con `Assets/Editor/CoverArt.cs`:

```
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.CoverArt.Candidates -shotDir <carpeta>   (varias vistas)
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.CoverArt.Save -view 2                    (guarda ícono y portada)
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.CoverArt.Screenshots                     (capturas → Promo/Capturas)
```

Las capturas para la página (`Promo/Capturas`, 1920×1080, sin interfaz) se toman con la linterna del jugador y **sin la criatura**, para no hacer spoilers.

### Tráiler
`Promo/Trailer_TheLastNight.mp4` (56 s, 1920×1080, 30 fps). Tampoco muestra a la criatura: solo se oye una vez, en la oscuridad. Se hace en dos pasos:

```
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.Trailer.Render -outDir <carpeta> [-preview]
blender -b --factory-startup --python Tools/Blender/trailer_edit.py -- <carpeta> Assets/Resources/Fuentes Promo/Trailer_TheLastNight.mp4
```

`Trailer.Render` (en `Assets/Editor/Trailer.cs`) renderiza las 8 tomas cuadro por cuadro y exporta los sonidos del juego; con `-preview` saca un solo cuadro por toma para revisar encuadres. `trailer_edit.py` monta textos, cortes, fundidos y sonido, y codifica el MP4 (H.264 + AAC).

### Capturas y rendimiento
El ejecutable acepta `-capturaUI <carpeta>`: juega solo una secuencia fija (aviso, menú, introducción, objetos, inventario, pausa, espejo, muerte y final) y guarda capturas reales con la interfaz. En el registro escribe los fps de cada toma, así que también sirve como prueba de rendimiento:

```
TheLastNight.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -capturaUI C:\capturas
```

---

## Pruebas automáticas

`Assets/Editor/SmokeTest.cs` juega una partida dentro del editor y registra `PASS`/`FAIL` por cada comprobación (86 en el juego completo y 19 en el demo). Termina con `RESULTADO: OK` o `FALLÓ` y en modo batch sale con código 0 o 1.

```
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SmokeTest.Run      -logFile smoke.log
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SmokeTest.RunDemo  -logFile smoke_demo.log
```

(sin `-quit`: la prueba sale sola). Unity debe estar cerrado para correrlas en batch.

**Juego completo (`Run`)** comprueba, entre otras cosas:
- menú, aviso de audífonos, controles reasignables, pausa;
- subir y bajar todas las escaleras con el `CharacterController` real (incluido el mausoleo);
- que cada objeto se pueda tomar apuntando aproximadamente;
- recuerdos: suben la amenaza una sola vez, se pueden volver a ver, la criatura grita y aparece;
- llaves y puertas, guardado de partida, inventario (medicamento, foto, vela, inventario lleno);
- espejos, pasos según la superficie, que no se incluyan las voces provisionales de Lucía, grabaciones de sonido;
- los tres caminos que terminan la partida: escapar («La verdad»), cordura en cero y ser atrapado, con la animación de muerte (posición, huesos y cámara verificados).

**Demo (`RunDemo`)** comprueba que pide exactamente los 4 recuerdos y 4 documentos de los dos pisos, que el ático, el sótano y el mausoleo **no se pueden cruzar caminando**, que no aparece la llave del sótano, que no hay voz de Lucía, que los avisos cambian al pasar a inglés y que reunirlo todo termina en «FIN DE LA DEMO».

**Idiomas (`LanguageTest`)**, sin entrar a Play Mode: que los cuatro idiomas tengan las mismas líneas, con los mismos huecos `{0}`, avisos `E - ` y etiquetas de formato; que exista cada línea que pide el código; que cada historia traducida tenga los mismos recuerdos, documentos y finales; que haya créditos por idioma, y que las fuentes del juego tengan **todas las letras** usadas (lee el mapa de caracteres del .ttf; Unity no detecta las que faltan).

```
Unity.exe -batchmode -quit -projectPath . -executeMethod TheLastNight.EditorTools.LanguageTest.Run -logFile idiomas.log
```

Además, al armar la escena, `SceneBuilder` verifica con el NavMesh qué llaves, objetos y escondites se alcanzan desde la entrada y avisa de lo que no.

---

## Cómo está hecho el contenido

El contenido se genera con scripts; la idea es poder rehacerlo todo sin editar a mano.

```
Blender (mansion_gen.py) ──► mansion.blend ──► Tools/Blender/export_unity.py ──► Assets/Models/Mansion
                                                                                   │
Unity: TheLastNight → Armar escena Mansión (SceneBuilder) ◄────────────────────────┘
        └─► Assets/Scenes/Mansion.unity
```

- **La mansión** la genera `mansion_gen.py` en Blender (habitaciones, puertas, llaves, escaleras, mobiliario victoriano, texturas CC0). Los nombres de los objetos de Blender definen la jugabilidad en Unity: `Puerta__*`, `Llave__*`, `Objeto__*`, `Documento__*`, `Recurso__*`, `Escondite__*`, `Aparicion__*`, `Espejo__*`…
- **La criatura**: modelo generado con CGTrader AI a partir del arte conceptual del equipo; rig y animaciones hechos en Blender. `Tools/Blender/monster_kill_anim.py` crea la animación de muerte («Matar»).
- **Otras herramientas de Blender** (`Tools/Blender`): `export_unity.py` (exportar a Unity), `story_images.py` (ilustraciones de recuerdos y documentos), `inventory_icons.py` (íconos del inventario), `mirror_face.py` (cara de los espejos).
- **Audio** (`Tools/Audio`): `grito_jugador.py` y `puertas.py` preparan las grabaciones (recorte, compresión, golpes de pestillo sintetizados); `lucia_tts.ps1` y `lucia_voices.py` generan voces provisionales de Lucía **solo para pruebas locales**: quedan en `Tools/Audio/Voces_TTS_provisionales` (ignorada por git) y nunca entran al juego. Las grabaciones reales van en `Assets/Resources/Voces/Lucia` con los mismos nombres de archivo.

Los scripts se corren con Blender en modo batch, por ejemplo:
```
blender -b --python Tools/Audio/puertas.py -- Tools/Audio/puerta_original.mp3 Assets/Resources/Sonidos
```

Los archivos fuente de Blender (`mansion_gen.py`, `mansion.blend`, `casa_abandonada.blend` y `AnimacionMonstruo_anim.blend` con todas las animaciones) están en **`Tools/Blender/Fuentes`**. Su [LEEME](Tools/Blender/Fuentes/LEEME.md) explica cómo descargar las texturas de ambientCG (no se suben: 262 MB, CC0) y los comandos para regenerar y exportar la mansión y la criatura.

---

## Estructura del repositorio

```
Assets/
  Scripts/
    Core/           GameState, guardado, finales, Edition y DemoMode (demo)
    Monster/        IA de la criatura, apariciones, amenaza, muerte (KillCamera, KillGore)
    Sanity/         cordura, alucinaciones, espejos, foto de Lucía
    Atmosphere/     efectos de pantalla, luces y eventos, linterna, CCTV
    Audio/          AudioManager, sonidos generados por código, voces de Lucía
    Interactables/  objetos de historia, recursos, caja musical, ataúd
    UI/             interfaz, menús, controles, guía y consejos
    Diagnostics/    capturas automáticas (-capturaUI)
    FirstPersonController, PlayerInteractor, Inventory, Door, HidingSpot…
  Editor/           SceneBuilder (arma las escenas), BuildTools, SmokeTest, CoverArt
  Resources/        Historia*.json (historia), Creditos*.txt, Idiomas/ (interfaz), imágenes, íconos, sonidos, voces, fuentes
  Models/           mansión, casa antigua y criatura (exportados de Blender)
  Scenes/           Mansion.unity (juego), Casa.unity (prueba)
  Art/              ícono y portada
  Shaders/          CCTV y espejo
Tools/
  Blender/          scripts de exportación y generación de contenido
    Fuentes/        archivos originales: generador de la mansión, .blend de la mansión, casa y criatura
  Audio/            grabaciones originales y scripts de audio
  Referencias/      modelos de referencia del equipo (no se usan en el juego)
```

Para cambiar los textos de la historia basta con editar `Assets/Resources/Historia.json` (y sus traducciones `Historia_en/pt/fr.json`); los créditos están en `Assets/Resources/Creditos.txt` (y `Creditos_en/pt/fr.txt`). Ver [Idiomas](#idiomas).

---

## Créditos y licencias

Un juego de **AXOLOTL**:

- **Dirección y diseño de juego:** Luis Pablo Pérez Fuentes
- **Programación y desarrollo:** Luis Pablo Pérez Fuentes
- **Arte y diseño visual:** Ximena Flores Soto, Vanessa Negrete Juarez, Lluvia Gonzalez Luviano
- **Modelado 3D:** Luis Pablo Pérez Fuentes, Alexis Jesus Apaez Sotelo, Diego Daniel Gomez Nava
- **Historia y narrativa:** Luis Pablo Pérez Fuentes, Ximena Flores Soto
- **Pruebas y control de calidad:** Ximena Flores Soto, Vanessa Negrete Juarez, Lluvia Gonzalez Luviano

Recursos de terceros:

| Recurso | Origen | Licencia |
|---|---|---|
| Modelo 3D de la criatura | Generado con inteligencia artificial (CGTrader AI, plan de pago) a partir del arte conceptual de AXOLOTL | Propiedad de AXOLOTL según los términos de CGTrader AI; se declara como contenido generado con IA |
| Grito del protagonista | «Male Horror Scream 08», de Universfield (Pixabay) | Licencia de contenido de Pixabay |
| Sonido de puertas | «Squeaky Bathroom Door», de freesound_community (Pixabay) | Licencia de contenido de Pixabay |
| Texturas | ambientCG.com | CC0 (dominio público) |
| Fuente «Special Elite» | Astigmatic | Apache License 2.0 |
| Fuente «Creepster» | Sideshow | SIL Open Font License 1.1 |
| Canción de cuna | Johannes Brahms, «Wiegenlied», Op. 49 n.º 4 | Dominio público |

Ninguna versión incluye voz de Lucía: las voces provisionales hechas con el texto a voz de Windows no tienen una licencia clara para usarse en un juego, así que se sacaron del juego y del repositorio. Se reemplazarán por grabaciones reales.

Hecho con **Unity** y **Blender**.

© 2026 AXOLOTL — THE LAST NIGHT: La mansión Albarrán. Todos los derechos reservados sobre el contenido original. Los recursos de terceros conservan sus respectivas licencias.
