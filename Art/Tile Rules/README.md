# Reglas de tiles de la piedra (16 px)

La piedra se arma con tiles de 16×16 de `Art/Castle_Tileset_Bigger2.psd`. Cada situación distinta en la que puede
estar un tile (qué piedra y qué aire tiene alrededor) es un **caso**. El script encuentra todos los casos en las salas
y en niveles generados, y usa para cada uno el tile que le corresponde de la hoja.

Correr: `python -I "Art/Tile Rules/make_16_only.py"`

## Archivos
- `make_16_only.py`: las reglas (`classify()`) y qué tile de la hoja usa cada caso (`DONE`, `ADD_POS`).
- `Test_16px_Rooms.png`: las 19 salas. `Test_16px_Stages.png`: 4 niveles completos (semillas 1-4).

## Cómo se agrega un caso
1. Dibujarlo en Bigger2, en contexto, como las plataformas de y 144-192.
2. Agregar su posición a `ADD_POS` en el script (y su regla en `classify()` si es un caso nuevo).
3. Correr el script: la terminal lista los casos que faltan y los tests los muestran con su número.

## Cómo se arma la grilla
Las salas son de celdas de 8 px. Para la prueba de 16 px, cada 2×2 celdas son un tile, que es piedra si al menos 2 de
sus 4 celdas lo son (así las plataformas y muros de 1 celda quedan como 1 tile). `#` y `V` cuentan como piedra.

## 8 px (paso 5)
`python -I "Art/Tile Rules/make_8_mock.py"`: la piedra en las celdas reales de 8 px. Cada sala se corta en piezas de
16 px donde se puede y una franja de 8 px en el medio de los tramos de largo impar (cortes locales: un escalón en otra
parte no corta este muro). Cada pieza es un caso más su tamaño (16x16, 16x8, 8x16, 8x8). Usa los tiles de 16 y los
alargadores de Bigger2 (16x8 en 48,32 y 48,40; 8x16 en 48,48 y 56,48). Escribe `Test_8px_Rooms.png`,
`Test_8px_Stages.png`; la terminal lista los casos que faltan.
