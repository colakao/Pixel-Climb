# Reglas de tiles de la piedra (16 px)

La piedra se arma con tiles de 16×16 de `Art/Castle_Tileset_Bigger2.psd`. Cada situación distinta en la que puede
estar un tile (qué piedra y qué aire tiene alrededor) es un **caso**. El script encuentra todos los casos en las salas
y en niveles generados, y usa para cada uno el tile que le corresponde de la hoja.

Correr: `python -I "Art/Tile Rules/make_16_only.py"`

## Archivos
- `make_16_only.py`: las reglas (`classify()`) y qué tile de la hoja usa cada caso (`DONE`, `ADD_POS`).
- `Album_View.png`: el álbum para mirar. Un recorte de sala real por caso, el tile del caso enmarcado, con su nombre.
  Los que faltan aparecen en color plano con su número.
- `Album.png`: el mismo álbum a 1 px = 1 px del arte. Se puede dibujar encima de un tile en color plano; al volver a
  correr el script, ese dibujo pasa a ser el tile del caso. Solo se leen los tiles del medio; el resto se redibuja.
- `Album.json`: el lugar de cada caso en el álbum, para que los dibujos no cambien de caso.
- `Test_16px_Rooms.png`: las 19 salas. `Test_16px_Stages.png`: 4 niveles completos (semillas 1-4).

## Cómo se agrega un caso
1. Dibujarlo en Bigger2 (en contexto, como las plataformas de y 144-192) o en su casilla de `Album.png`.
2. Si va en Bigger2: agregar su posición a `ADD_POS` en el script (y su regla en `classify()` si es un caso nuevo).
3. Correr el script y revisar `Album_View.png` y los tests.

## Cómo se arma la grilla
Las salas son de celdas de 8 px. Para la prueba de 16 px, cada 2×2 celdas son un tile, que es piedra si al menos 2 de
sus 4 celdas lo son (así las plataformas y muros de 1 celda quedan como 1 tile). `#` y `V` cuentan como piedra.

## Siguiente
Volver a las celdas de 8 px un caso a la vez: primero los alargadores de 1 celda de Bigger2 (16×8 en 48,32 y 48,40;
8×16 en 48,48 y 56,48), para paredes y suelos de largo impar; después los escalones de 8 px.
