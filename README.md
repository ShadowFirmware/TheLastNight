# THE LAST NIGHT — La mansión Albarrán

Juego de terror en primera persona para Windows, hecho en Unity por **AXOLOTL**. Versión actual: **1.2.0** (juego completo y demo).

Hace veinte años que Tomás no pisa la mansión de su familia. Tenía doce cuando lo enviaron a un internado, la misma semana en que enterraron a su hermana Lucía. Esta mañana llegó una carta sin remitente, con letra de niña: *«Tomi, ven a casa. Te estoy esperando.»*

Esta noche Tomás vuelve a la mansión Albarrán: tiene que descubrir qué le pasó a Lucía y salir con vida. Algo vive en la casa con él.

> Contiene escenas de terror, violencia, sangre y sonidos intensos. Se recomienda jugar con audífonos.

---

## Índice

1. [Cómo jugar](#cómo-jugar)
2. [Requisitos](#requisitos)
3. [Funcionalidades](#funcionalidades)
4. [Idiomas](#idiomas)
5. [Multijugador](#multijugador)
6. [Juego completo y demo](#juego-completo-y-demo)
7. [Abrir el proyecto en Unity](#abrir-el-proyecto-en-unity)
8. [Compilar](#compilar)
9. [Pruebas automáticas](#pruebas-automáticas)
10. [Cómo está hecho el contenido](#cómo-está-hecho-el-contenido)
11. [Componentes de Unity](#componentes-de-unity)
12. [Estructura del repositorio](#estructura-del-repositorio)
13. [Créditos y licencias](#créditos-y-licencias)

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
| Hablar (multijugador, modo «pulsar para hablar») | `V` |
| Pausa / volver | `Esc` |

### Objetivo

- Los objetos cambian de lugar **en cada partida nueva** (Continuar los deja donde estaban).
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
- Salón de música (piano de cola, violonchelo, arpa, gramófono, violín), ático lleno de muebles y objetos, y el laboratorio del experimento (generador, tanques, lámpara quirúrgica, instrumentos y tablero).
- **Objetos al azar** (`Core/ItemShuffle`): en cada partida nueva los recuerdos, documentos y recursos se reparten por toda la casa, incluidos ático, sótano y cripta (la nota de Julián se queda con el esqueleto). La semilla va en la partida guardada; en el demo solo se mezclan entre la planta baja y el primer piso.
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
- **Piano** del salón de música: toca la canción de cuna desafinada; calma un poco, pero se oye en toda la casa y la criatura viene.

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
- Menú principal sobre el jardín (con la canción de cuna lenta y lejana de fondo y un clic suave en cada opción), pausa, opciones, controles reasignables, «Cómo jugar» y créditos.
- Pantalla completa, ventana sin bordes o ventana (**Opciones → Pantalla**).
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

## Multijugador

Modo **cooperativo de 2 a 4 jugadores**, aparte del modo de un jugador (que no cambia): botón **Multijugador** en el menú principal, solo en el juego completo. Está terminado: se hizo en la rama `multijugador` y el plan completo está en el documento del equipo.

- **Fase 0 (lista):** registro de jugadores (`Players`), `Session` (en red, leer y pausar no detienen el mundo), un solo punto de interacción y la criatura elige objetivo entre los jugadores.
- **Fase 1 (lista):** el anfitrión crea una sala y comparte un código de 6 letras (Unity Relay con *Multiplayer Services*); los demás lo escriben en «Unirse con código». Cada jugador sigue usando su personaje de siempre y los demás lo ven como un avatar en red (`Resources/Red/Avatar`, hecho por `Editor/MultiplayerBuilder`). En esta fase la criatura no aparece y no se toca la partida guardada de un jugador.
- **Personaje:** el protagonista de Mixamo (`Assets/Models/Protagonista`, preparado por `Tools/Blender/mixamo_import.py`) con sus animaciones: quieto, caminar, correr, agachado y atrapado.
- **Fase 2 (lista):** la casa es una sola para todo el grupo (`Net/HouseSync`): puertas, llaves, recuerdos, documentos, recursos y caja musical. Quien usa algo le pide al anfitrión, que decide (el primero que toma una vela se la lleva) y avisa a todos; los demás ven «Jugador 2 encontró…». El progreso y la amenaza son del grupo. Esconderse, el inventario y volver a leer siguen siendo de cada uno.
- **Fase 3 (lista):** la criatura vive solo en el anfitrión (`Net/MonsterNet`): los invitados ven una copia que sigue su posición, animación, saltos y rugidos. Caza a cualquiera del grupo (`Monster/Prey`: el jugador local o el avatar de otro) y oye los ruidos de todos. Si atrapa a alguien (`Net/CoopCapture`), la víctima ve su muerte como jugando solo y los demás ven el ataque desde fuera; luego despierta encerrado en su celda bajo la cripta (4 celdas nuevas en `mansion_gen.py`, al oeste de la antesala) y la llave de esa celda aparece en algún lugar de la casa: quien la encuentra y abre la celda lo libera. Si atrapa a todos, termina la partida. Desmayarse por cordura también lleva a la celda. Con cada jugador la criatura es más agresiva (aparece N veces más seguido, persigue N veces más tiempo...) y más monstruosa (más grande, más oscura).
- **Fase 4 (lista):** cordura, inventario, alucinaciones y sustos son de cada jugador. La pausa en red abre el menú solo para quien la abre: la casa y la criatura siguen. La reja solo se abre con todos los que no están encerrados junto a ella; quien se queda en una celda recibe el final «Abandonado». El ataúd de Lucía termina la noche para todo el grupo. El anfitrión guarda el progreso del grupo (`Net/CoopSave`, archivo aparte del de un jugador) y «Continuar partida en grupo» empieza una sala desde ahí. Chat de voz por proximidad (`Net/VoiceChat`, Vivox): solo en salas por internet, se apaga en Opciones; la criatura oye a quien habla fuerte.
- **Después de la fase 4:**
  - **Nombres:** campo «Tu nombre» (hasta 16 letras, se recuerda); la sala, los avisos («Ana encontró…») y la etiqueta sobre la cabeza de los demás lo usan. Sin nombre: «Jugador N».
  - **Llaves individuales** (`Net/KeyRing`): cada llave es de quien la toma y solo esa persona abre su puerta; si la atrapan o se desmaya, sus llaves caen al piso para que otro las recoja.
  - **Volver a la sala** al terminar una partida en red (`Enter`; `Esc` sale al menú): si el anfitrión vuelve, todos vuelven con él, la casa empieza de nuevo y la conexión y la voz siguen. En red, el anfitrión envía la semilla de los objetos: todos tienen la misma casa.
  - **Sala:** ping de cada jugador (también el anfitrión), estado del chat de voz con botón «Reintentar voz», opciones y volumen de cada jugador (también en Pausa → Voces). La sala rechaza a quien tenga otra versión del juego.
  - **Micrófono:** activación por voz, pulsar para hablar (`V`, reasignable) o apagado; una marca junto al nombre indica quién habla.
  - **Captura vista desde fuera:** los demás ven la garra, la decapitación y el cuerpo que cae con física.
  - Los avatares siempre se animan con la velocidad real de cada jugador (ya no se deslizan).
- **Fase 5 (lista):** probado con varias personas en distintas laptops por internet; el balance de la criatura según el número de jugadores quedó como está.

**Para jugar por internet** el proyecto debe estar vinculado a Unity Gaming Services (Unity: *Edit → Project Settings → Services*) con Relay, Lobby y Vivox activados. El repositorio ya está vinculado (la clave de Vivox no se incluye). Sin eso, el juego avisa que el multijugador por internet no está activado.

**Prueba automática de red** (dos copias del juego en la misma computadora, conexión directa, sin internet):

```
TheLastNight.exe -pruebaRed anfitrion <carpeta>
TheLastNight.exe -pruebaRed invitado  <carpeta>
```

Cada una registra `[PruebaRed] PASS/FAIL` y `RESULTADO`, y guarda una captura de lo que ve. Un cuarto argumento elige el escenario: `base` (por omisión: conexión, casa compartida, criatura, celdas y rescate), `guardar` y luego `continuar` (partida en grupo guardada), `fase4` (pausa, reja y final «Abandonado»), `revancha` (escapar, volver a la sala y jugar otra partida) e `internet` (sala real por Unity Relay con código y chat de voz). Para una partida por red local sin internet: `-red directo <ip del anfitrión>`.

---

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

La portada y el banner actuales (`Promo/Banner.png`) llevan el título en relieve con brillo rojo, en tres pasos (fondo sin letras → letras en Blender → composición):

```
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.CoverArt.Hero [-shotDir Promo/Fondos]
blender -b --factory-startup --python Tools/Blender/cover_title.py -- <titulo.png> <ancho> <alto> Tools/Blender/Portada/portada.json
Unity.exe -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.CoverArt.Compose -fondo <fondo.png> -titulo <titulo.png> -salida <salida.png>
```

`Tools/Blender/Portada/portada.json` y `banner.json` definen las líneas del título (texto, fuente, tamaño y posición).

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

`Assets/Editor/SmokeTest.cs` juega una partida dentro del editor y registra `PASS`/`FAIL` por cada comprobación (más de 90 en el juego completo y unas 20 en el demo). Termina con `RESULTADO: OK` o `FALLÓ` y en modo batch sale con código 0 o 1.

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
- que los objetos cambien de lugar en cada partida (repartidos por todos los niveles) y que el piano se pueda tocar;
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
- **Otras herramientas de Blender** (`Tools/Blender`): `export_unity.py` (exportar a Unity), `cover_title.py` (título de la portada y el banner), `story_images.py` (ilustraciones de recuerdos y documentos), `inventory_icons.py` (íconos del inventario), `mirror_face.py` (cara de los espejos).
- **Audio** (`Tools/Audio`): `grito_jugador.py` y `puertas.py` preparan las grabaciones (recorte, compresión, golpes de pestillo sintetizados); `lucia_tts.ps1` y `lucia_voices.py` generan voces provisionales de Lucía **solo para pruebas locales**: quedan en `Tools/Audio/Voces_TTS_provisionales` (ignorada por git) y nunca entran al juego. Las grabaciones reales van en `Assets/Resources/Voces/Lucia` con los mismos nombres de archivo.

Los scripts se corren con Blender en modo batch, por ejemplo:
```
blender -b --python Tools/Audio/puertas.py -- Tools/Audio/puerta_original.mp3 Assets/Resources/Sonidos
```

Los archivos fuente de Blender (`mansion_gen.py`, `mansion.blend`, `casa_abandonada.blend` y `AnimacionMonstruo_anim.blend` con todas las animaciones) están en **`Tools/Blender/Fuentes`**. Su [LEEME](Tools/Blender/Fuentes/LEEME.md) explica cómo descargar las texturas de ambientCG (no se suben: 262 MB, CC0) y los comandos para regenerar y exportar la mansión y la criatura.

---

## Componentes de Unity

Casi todo lo arma el código: `SceneBuilder` (en el editor) pone los componentes en la escena al armarla, y algunos scripts los crean al jugar. Esta es la lista de lo que se usa de Unity y para qué.

### Física y colisiones

| Componente | Dónde | Cómo funciona aquí |
|---|---|---|
| **CharacterController** | Jugador | Mueve al jugador con colisión contra paredes y suelo sin usar física de cuerpos: caminar, correr, agacharse (cambia la altura de la cápsula), saltar y subir escaleras (con rampas invisibles). |
| **MeshCollider** | Toda la mansión | El modelo de Blender se importa con `addCollider = true`, así que cada pared, piso y mueble choca con su forma real. También lo usan los rayos de visión y de pasos. |
| **BoxCollider** | Objetos que se toman, barreras del demo | En llaves, recuerdos, documentos y recursos es un *trigger* (no bloquea) un poco más grande que el objeto, para apuntarle sin tener que ser exacto. En el demo, las barreras de ático, sótano y mausoleo son sólidas. |
| **SphereCollider** | Piano, cabeza del avatar | *Trigger* sobre el teclado del piano para que la mira lo encuentre; esfera en la cabeza del cuerpo que cae al ser atrapado en multijugador. |
| **CapsuleCollider + Rigidbody + CharacterJoint** | Avatar en multijugador | Cuando atrapan a un compañero, su cuerpo se vuelve *ragdoll*: una cápsula con Rigidbody por hueso, unidas con CharacterJoint, que cae con la física. Es el único lugar con Rigidbody: el resto del juego no necesita física de cuerpos. |
| **Physics.Raycast / RaycastAll / OverlapSphere** | Muchos scripts | Rayos invisibles para preguntar «¿hay algo en medio?»: qué objeto apunta el jugador, si la criatura te ve, si una luz alumbra un punto, sobre qué superficie pisas, dónde colocar los objetos al azar, si el nombre de un compañero está a la vista. |

### Navegación (AI Navigation)

| Componente | Cómo funciona aquí |
|---|---|
| **NavMeshSurface** | Al armar la escena, `SceneBuilder` calcula (*bake*) el mapa de zonas caminables de toda la casa (`Mansion_NavMesh.asset`). |
| **NavMeshAgent** | La criatura: calcula el camino hacia su objetivo por pasillos y escaleras y lo recorre. Su velocidad cambia según el estado (seguir, perseguir) y la amenaza. |
| **NavMeshObstacle** (*carving*) | Las puertas con llave y las barreras del demo «cortan» el NavMesh: la criatura no puede pasar hasta que se abren. |
| **NavMeshModifier** | Las hojas de las puertas se excluyen del cálculo para que el paso quede caminable aunque estén cerradas; la criatura las abre al llegar. |
| **NavMesh.SamplePosition / CalculatePath** | Buscar un punto caminable cercano (apariciones, celdas) y comprobar al armar la escena qué llaves, objetos y escondites se alcanzan desde la entrada. |

### Luces y gráficos (URP)

| Componente | Cómo funciona aquí |
|---|---|
| **Light — Directional** | La luna, con sombras suaves. |
| **Light — Point** | Focos de las habitaciones (sin sombras, para que rinda), el brillo de color de los objetos (azul, amarillo, naranja, verde) y la llama de la vela. `LightFlicker` las hace parpadear y `EnvironmentManager` las apaga con la amenaza. |
| **Light — Spot** | La linterna del jugador (y la de los compañeros, sin sombras). `FlashlightController` la hace fallar cuando la criatura está cerca. |
| **Camera** | La del jugador, la del menú (se mueve despacio sobre el jardín), la de la muerte (`KillCamera`) y las cámaras de seguridad. |
| **RenderTexture** | Las cámaras del CCTV dibujan en texturas pequeñas que se muestran en los monitores del sótano. |
| **Volume (post-procesado)** | Un Volume global con grano, viñeteado, aberración cromática, bloom, ajuste de color y tonemapping. `ScreenEffects` agrega otro con más prioridad que sube la estática y la distorsión según la cordura y la cercanía de la criatura. |
| **Niebla y luz ambiente** (`RenderSettings`) | Niebla exponencial cuadrada y ambiente oscuro; el evento final los cambia. |
| **Shaders propios** | `Shaders/CCTV.shader` (líneas, ruido y fallas de los monitores) y `Shaders/MirrorGhost.shader` (la cara en los espejos). El resto usa *URP/Lit* y *URP/Unlit*. |
| **ParticleSystem** | La sangre de la muerte (`KillGore`): chorro por latido y goteo. |
| **MeshRenderer / SkinnedMeshRenderer / MeshFilter** | Dibujan la casa y los objetos; la criatura y el protagonista usan SkinnedMeshRenderer (malla que se deforma con sus huesos). |
| **TextMesh** | El rótulo de cada grabación del CCTV (cámara, fecha y hora), pegado frente a su cámara. |
| **QualitySettings / Screen** | Calidad, pantalla completa, ventana sin bordes o ventana, desde Opciones. |

### Animación

| Componente | Cómo funciona aquí |
|---|---|
| **Animator + AnimatorController** | La criatura (`Animations/Monstruo.controller`: caminar, correr, saltar, rugir, matar) y el protagonista de Mixamo en multijugador (quieto, caminar, correr, agachado, atrapado). El código les pasa la velocidad (`SetFloat`) y los eventos (`SetTrigger`). |
| **Avatar humanoide / HumanBodyBones** | El protagonista es humanoide: el código busca sus huesos (cabeza, pecho, brazos) para el ragdoll y para la cámara de la muerte. |
| **AnimationClip** | Animaciones hechas en Blender (la criatura) y en Mixamo (el protagonista). |

### Sonido

| Componente | Cómo funciona aquí |
|---|---|
| **AudioSource** | Cada sonido sale de un AudioSource. Los de la casa son 3D (`spatialBlend = 1`, se oyen desde su lugar y bajan con la distancia): puertas, pasos, criatura, caja musical, piano. Los de la interfaz y la música del menú son 2D. |
| **AudioListener** | En la cámara del jugador (o en la del menú): los «oídos». |
| **AudioClip.Create** | `ProceduralAudio` genera por código los sonidos que no tienen grabación (latido, estática, golpes, la canción de cuna). |
| **AudioReverbFilter + AudioEchoFilter** | El grito de la criatura resuena con eco por toda la casa. |
| **AudioLowPassFilter + AudioDistortionFilter** | Para la voz de Lucía a través de la criatura (preparado, sin voces por ahora). |

### Entrada e interfaz

| Qué | Cómo funciona aquí |
|---|---|
| **Input System** (`Keyboard.current`, `Mouse.current`) | Solo el sistema de entrada nuevo. `UI/Controls.cs` guarda la tecla de cada acción y permite cambiarlas. |
| **IMGUI** (`OnGUI`) | Los menús, el HUD, el inventario, la lectura de documentos y los finales se dibujan con IMGUI sobre un lienzo virtual de 1080p que se escala a cualquier resolución. Por eso **no hay Canvas ni EventSystem** en la escena: IMGUI recibe el ratón y el teclado por sí solo. |
| **Cursor** | Se bloquea al jugar y se libera en los menús. |

### Datos, escenas y servicios

| Qué | Cómo funciona aquí |
|---|---|
| **Resources.Load** | Textos (`Historia*.json`, `Idiomas/*.txt`, créditos), imágenes, íconos, sonidos, fuentes y el avatar de red. |
| **JsonUtility** | Lee la historia y guarda la partida (un jugador y en grupo). |
| **PlayerPrefs** | Opciones: idioma, calidad, volumen, sensibilidad, teclas, nombre de jugador. |
| **SceneManager / DontDestroyOnLoad** | Volver a cargar la mansión (nueva partida, volver a la sala) sin perder la conexión de red ni el chat de voz. |
| **Corrutinas** (`StartCoroutine`) | Secuencias con tiempo: introducción escrita a máquina, sustos, la muerte, los finales. |

### Multijugador (Netcode for GameObjects y Unity Gaming Services)

| Componente | Cómo funciona aquí |
|---|---|
| **NetworkManager + UnityTransport** | Los crea `Net/CoopNetwork` al abrir una sala: el anfitrión es servidor y jugador a la vez; los demás se conectan por Unity Relay (o directo por IP en red local). |
| **NetworkObject + NetworkTransform** | El avatar de cada jugador (`Resources/Red/Avatar`): su posición y giro viajan por red desde su dueño. |
| **NetworkVariable** | Datos de cada avatar que todos ven: nombre, agachado, escondido, corriendo, atrapado, velocidad y ping. |
| **CustomMessagingManager** (mensajes con nombre) | La casa compartida, la criatura, las capturas, las llaves y el guardado se avisan con mensajes: quien usa algo le pide al anfitrión, que decide y avisa a todos. |
| **Unity Services: Authentication, Lobby, Relay** | Inicio de sesión anónimo (sin cuenta), la sala con código de 6 letras y la conexión por internet sin abrir puertos. |
| **Vivox** | Chat de voz por proximidad (`Net/VoiceChat`). |

### Componentes propios (scripts del juego)

Cada script es un componente que se pone en un objeto. Los principales:

| Componente | En qué objeto | Qué hace |
|---|---|---|
| `FirstPersonController` | Jugador | Movimiento, cámara, ruido que hace al moverse. |
| `PlayerInteractor` | Jugador | Encuentra lo que apuntas y lo usa con `E`. |
| `Inventory`, `SanitySystem`, `PhotoController` | Jugador | Inventario de 4 espacios, cordura, foto de Lucía. |
| `Door`, `KeyPickup`, `HidingSpot` | Puertas, llaves, roperos y camas | Abrir/cerrar con llave, tomar llaves, esconderse. |
| `StoryItem`, `ResourcePickup`, `MusicBox`, `Piano`, `LuciaCoffin` | Objetos de la casa | Recuerdos y documentos, recursos, caja musical, piano, ataúd. |
| `MonsterAI`, `MonsterAudio`, `KillGore`, `KillCamera` | Criatura | Máquina de estados, sonidos, sangre y cámara de la muerte. |
| `LightFlicker`, `FlashlightController`, `EnvironmentManager`, `ScreenEffects`, `CctvSystem` | Luces, cámara, sistemas | Atmósfera y reacciones de la casa. |
| `SurfaceTags` | Pisos | Qué material hay bajo los pies (madera, piedra, pasto). |
| `GameManager`, `AudioManager`, `UIManager`, `MenuManager` | Objeto de sistemas | La partida, el sonido, la interfaz y los menús. |
| `NetAvatar`, `HouseSync`, `MonsterNet`, `CoopCapture`, `KeyRing`, `VoiceChat` | Red | Multijugador (ver arriba). |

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
    Interactables/  objetos de historia, recursos, caja musical, piano, ataúd
    UI/             interfaz, menús, controles, guía y consejos
    Net/            multijugador: conexión y sala, avatares, casa compartida, criatura, capturas, llaves, guardado en grupo, chat de voz
    Diagnostics/    capturas automáticas (-capturaUI) y prueba de red (-pruebaRed)
    FirstPersonController, PlayerInteractor, Inventory, Door, HidingSpot…
  Editor/           SceneBuilder (arma las escenas), BuildTools, SmokeTest, CoverArt
  Resources/        Historia*.json (historia), Creditos*.txt, Idiomas/ (interfaz), imágenes, íconos, sonidos, voces, fuentes
  Models/           mansión, casa antigua y criatura (exportados de Blender)
  Scenes/           Mansion.unity (juego), Casa.unity (prueba)
  Art/              ícono y portada
  Shaders/          CCTV y espejo
Tools/
  Blender/          scripts de exportación y generación de contenido
    Portada/        líneas del título de la portada y el banner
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
