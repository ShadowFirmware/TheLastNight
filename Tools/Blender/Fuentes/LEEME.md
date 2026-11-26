# Fuentes de Blender

Los archivos originales con los que se genera el contenido del juego. Con ellos se puede regenerar la mansión, la casa antigua y la criatura (con todas sus animaciones) y volver a exportarlas a Unity.

Para jugar, compilar o probar el juego **no** hacen falta: Unity usa lo ya exportado en `Assets/Models`.

```
Fuentes/
  Mansion/
    mansion_gen.py           genera la mansión (habitaciones, puertas, llaves, escaleras, muebles, jardín, mausoleo)
    mansion.blend            la mansión ya generada (salida de mansion_gen.py)
    casa_abandonada.blend    la casa antigua (escena de prueba Casa.unity)
  Monstruo/
    AnimacionMonstruo_anim.blend   modelo + rig + todas las animaciones (Quieto4, Caminar2/4, Correr2/4, Salto, Matar)
    build_rig.py, anim_locomocion.py, control_shapes.py   scripts con los que se armaron el rig y las animaciones
```

Todos los comandos se corren con Blender 5.x en modo batch (`blender` = la ruta a `blender.exe`). `<proyecto>` es la carpeta raíz de este repositorio.

---

## Mansión

### 1. Texturas (una sola vez)

Las texturas no están en el repositorio (262 MB). Son de [ambientCG](https://ambientcg.com) (CC0, gratis) y se descargan así:

1. Crea `Fuentes/Mansion/Texturas/`.
2. Para cada material de la tabla, abre `https://ambientcg.com/view?id=<ID>`, descarga el zip **JPG** de la resolución indicada y descomprímelo en `Texturas/<ID>/` (por ejemplo `Texturas/Wood080/Wood080_2K-JPG_Color.jpg`). El generador busca los archivos por su terminación (`_Color.jpg`, `_NormalGL.jpg`, `_Roughness.jpg`…), así que otra resolución también funciona.
3. Copia las ilustraciones del equipo: `Tools/Blender/Fotos/*.png` → `Texturas/Fotos/`.

`Texturas/Tintes/` la crea el generador solo.

| ID | Resolución | | ID | Resolución |
|---|---|---|---|---|
| Bark015 | 1K | | PavingStones149 | 1K |
| Cardboard003 | 1K | | Planks031B | 1K |
| Concrete032 | 2K | | Plastic018B | 1K |
| Concrete036 | 1K | | RoofingTiles008 | 2K |
| Concrete044D | 1K | | ScatteredLeaves009 | 1K |
| Fabric028 | 1K | | Tiles133D | 2K |
| Ground037 | 2K | | Wallpaper001C | 2K |
| Ground109 | 1K | | Wallpaper002C | 2K |
| Marble012 | 1K | | Wood080 | 2K |
| Metal021 | 1K | | WoodFloor043 | 2K |
| Metal041B | 1K | | WoodSiding008 | 1K |
| PaintedMetal012 | 1K | | PaintedWood005 | 1K |
| PaintedPlaster012 | 2K | | PaintedWood009C | 1K |

### 2. Generar, exportar y armar la escena

```
cd Tools/Blender/Fuentes/Mansion
blender -b --factory-startup --python mansion_gen.py -- mansion.blend
blender -b mansion.blend --python ../../export_unity.py -- mansion <proyecto>
```

Después, en Unity: **TheLastNight → Armar escena Mansión** (o `-executeMethod TheLastNight.EditorTools.SceneBuilder.BuildMansion` en batch, con Unity cerrado).

Reglas al cambiar la distribución en `mansion_gen.py` (tablas `ROOMS`, `DOORS`, `KEYS`, `STAIRS`, `STORY_OBJECTS`, `STORY_DOCUMENTS`, `RESOURCES`):

- **No edites la escena de Unity a mano**: se vuelve a generar.
- Los nombres de los objetos definen la jugabilidad (ver la cabecera de `mansion_gen.py`): `Puerta__*[__LLAVE_x]`, `Reja__*`, `Llave__x`, `Objeto__id`, `Documento__id`, `Recurso__tipo__n`, `Escondite__id` + `Salida__id`, `Aparicion__*`, `Espejo__*`.
- Al generar, la consola imprime `CLEARANCE total N`: mantenlo en **0** (pasillos y puertas libres de muebles).
- Al armar la escena, Unity avisa de todo lo que no se alcanza caminando desde la entrada; solo deben salir cosas detrás de puertas con llave.
- Luego corre las pruebas: **TheLastNight → Prueba automática** (y la de la DEMO).

## Casa antigua

```
blender -b Tools/Blender/Fuentes/Mansion/casa_abandonada.blend --python Tools/Blender/export_unity.py -- casa <proyecto>
```
y en Unity **TheLastNight → Armar escena Casa**.

---

## Criatura

### Texturas
`AnimacionMonstruo_anim.blend` busca sus texturas en su misma carpeta. Son las mismas que ya están en el proyecto; cópialas antes de abrirlo:

```
copy Assets\Models\Monster\horrific-creature-3d-model-rozvyvsrzsu_Material_01_*.png Tools\Blender\Fuentes\Monstruo\
```

### Animación de muerte y exportación

```
cd Tools/Blender/Fuentes/Monstruo
blender -b AnimacionMonstruo_anim.blend --python ../../monster_kill_anim.py               (rehace la acción «Matar» y guarda el .blend)
blender -b AnimacionMonstruo_anim.blend --python ../../monster_kill_anim.py -- --preview <carpeta>   (además renderiza vistas desde los ojos del jugador)
blender -b AnimacionMonstruo_anim.blend --python ../../export_unity.py -- monster <proyecto>
```

Después, en Unity: **TheLastNight → Armar escena Mansión** (siempre reconstruye el prefab y el animator del monstruo).

Notas:
- Los tiempos de «Matar» (zarpazo, mirada, mordida) están en las constantes de `MonsterAI` (`ImpaleTime`, `StareTime`, `LungeTime`, `BiteTime`, `KillLength`); si cambias los cuadros clave en `monster_kill_anim.py`, actualízalas.
- `monster_kill_anim.py` también crea el hueso **«Cara»** (centro de la cara), al que mira la cámara durante la muerte.
- `build_rig.py` y `anim_locomocion.py` son los scripts con los que se construyeron el esqueleto y los ciclos de caminar/correr; quedan como referencia. El `.blend` incluido ya contiene el resultado.

---

## Lo que no está aquí (a propósito)

- **Texturas de ambientCG**: se descargan (ver arriba).
- **Respaldos** (`*.blend1`, `mansion_gen_v1…v5_backup.py`, copias intermedias del monstruo): el historial de git cumple esa función.
- **El modelo original generado con CGTrader AI** (`tripo_pbr_model_….fbx`): ya está dentro de `AnimacionMonstruo_anim.blend`.

El `.gitignore` de esta carpeta evita subir por accidente las texturas descargadas y los respaldos.
