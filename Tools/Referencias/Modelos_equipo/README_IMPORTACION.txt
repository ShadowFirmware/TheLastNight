THE LAST NIGHT - UNITY STARTER PACK
15 archivos GLB con geometria low-poly y colores base. NO son modelos fotorrealistas ni tienen texturas PBR.

IMPORTAR A UNITY:
1. Unity 2022 LTS o Unity 6, proyecto URP.
2. Instalar glTFast desde Package Manager para importar GLB, o abrir los GLB en Blender y exportarlos a FBX.
3. Importar modelos a Assets/TheLastNight/Models. Los modelos estan en metros y usan eje Y vertical.
4. Crear un GameObject por modelo, agregar BoxCollider (ajustar tamano) y convertirlo a prefab.
5. Para objetos interactivos agregar TLNInteractable al GameObject.
6. Agregar TLNInteractionRaycast al jugador y asignar la camara; presionar E mirando al objeto.
7. Para velas y lamparas agregar una luz Point Light manualmente.

IMPORTANTE: Los modelos son prototipos de produccion temprana, no arte final.
El script de recogida solo desactiva el objeto; no incluye sistema persistente de inventario.
Los colores se incluyen como colores de vertices y su visualizacion depende del importador/material.
