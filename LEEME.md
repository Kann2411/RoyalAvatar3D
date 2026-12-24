# RoyalMundo3D

Proyecto de prueba del avatar 3D de RoyalGames. Es independiente del vestidor 2D (`RoyalAvatares`).

## Probarlo

1. Unity Hub, **Add project from disk**, y elegir esta carpeta.
2. Abrir `Assets/RoyalAvatar/PruebaAvatar.unity` y tocar **Play**.

| Tecla | Acción |
| --- | --- |
| WASD o flechas | Caminar |
| Shift | Correr |
| H | Saludar (también caminando) |
| B | Bailar o parar |
| Arrastrar el mouse | Girar la cámara |
| Rueda | Acercar o alejar |

## Qué hay adentro (`Assets/RoyalAvatar`)

- `Modelo/RoyalAvatar.fbx`: avatar con malla, esqueleto de Mixamo y la animación de estar quieto.
- `Animaciones/`: caminar, correr, saludar y bailar, sin malla.
- `Scripts/`: movimiento del avatar y cámara.
- `Generado/`: materiales, Animator y prefab. Los crea el menú **RoyalGames > Rearmar escena de prueba**, que también rehace la escena. Lo que se edite a mano ahí se pierde al volver a correrlo.
- `Pruebas/`: prueba automática que juega la escena y guarda imágenes en `Capturas/`.

## Para agregar una animación de Mixamo

Bajarla como **FBX for Unity**, **Without Skin**, con **In Place** si se desplaza. Usar en el Rig el Avatar de `RoyalAvatar@Walking.fbx` (Copy From Other Avatar): ese archivo está en pose T y es la referencia para todos.
