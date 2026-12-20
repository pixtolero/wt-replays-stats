# WT Replays Stats

[English](README.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | **Español** | [Italiano](README.it.md) | [Русский](README.ru.md)

Aplicación de Windows (WPF, .NET 8) que analiza tus repeticiones de War Thunder
(`.wrpl`) y genera **estadísticas de matchmaking**: la diferencia de **Battle
Rating** entre tu línea y el equipo enemigo, la composición de los equipos,
la tasa de victoria, la espera en cola, los mapas y los modos jugados…

## Funciones

- Escaneo de la carpeta de repeticiones (por defecto `Documents\My Games\WarThunder\Replays`)
- Lectura de repeticiones de cliente: mapa, modo (AB/RB/SB), tipo de batalla,
  fecha, jugadores, equipos, líneas, bajas/puntos, resultado del combate
- Estadísticas de matchmaking:
  - diferencia de BR (enemigos medios − tu BR, y BR máx. enemigo)
  - histogramas (diferencia de BR, BR enemigo medio)
  - tasa de victoria, tamaños de equipo, espera media en cola
  - tasa de victoria por diferencial de BR (por tramos: downtier fuerte →
    uptier fuerte), con el K/D del jugador local por tramo
  - puesto del jugador local en su equipo por puntuación (medio y «top %»,
    columna «Mi puesto» en la tabla de partidas)
  - mapas ordenados con tasa de victoria coloreada (rojo < 30 %, verde > 70 %)
  - tasa de victoria por hora (local) y por día de la semana
  - rachas de victorias/derrotas (la más larga y la actual)
  - puntuación del jugador local según la duración de la partida (puntos/min)
  - estadísticas del jugador local por nación y clase de vehículo
  - número medio de enemigos por encima de tu BR por partida
  - estadísticas por mapa y por modo
  - detección de vehículos ausentes de la base de BR (tarjeta + tooltip)
  - estadísticas del jugador local: bajas, muertes, asistencias, puntuación
    media, ratio K/D (acumuladas y por partida, columna «Mi K/D» en la tabla)
  - escuadrones: partidas en escuadrón, tasa de victoria en escuadrón vs en
    solitario (columnas «Escuadrón» en la tabla de jugadores)
  - equilibrio de equipos: diferencia media de BR entre el equipo 1 y el 2
    (histograma + contador de partidas desequilibradas ≥ 1.0)
  - evolución acumulada de bajas/muertes en el tiempo (curva)
  - mejores jugadores (bajas totales, todas las repeticiones) y eficacia por vehículo
  - ratio K/D por mapa
- Tabla de partidas + detalle completo de una partida (jugadores, vehículos, BR)
- Comprobación de nueva versión al arrancar (consulta las etiquetas de GitHub,
  no se envían datos)
- Historial persistente de las partidas del jugador local (archivo
  `%APPDATA%\WtReplayStats\history.json`), fusionado automáticamente en cada
  análisis — botón «Borrar historial» disponible
- Fuente y filtros: conmutación «Carpeta analizada» / «Historial completo»,
  filtros por período (preajustes: últimos 7/30 días, este mes, el mes pasado
  — o fechas personalizadas), modo y mapa, aplicados a las estadísticas y a la tabla
- Exportación CSV
- Base integrada vehículo → BR (extraída del datamine, actualizable mediante
  un archivo `brdb.json` en `%LOCALAPPDATA%\WtReplayStats`)
- Botón «Actualizar base de BR» (pestaña Acerca de): descarga el `wpcost` del
  datamine y regenera la base si el juego cambió los BR
- Interfaz disponible en **francés, inglés, español, alemán, italiano y ruso**
  (idioma del sistema detectado en el primer arranque)

## Uso

1. Ejecuta `WtReplayStats.exe`
2. Verifica la carpeta de repeticiones (prellenada), pulsa **Analizar**
3. Consulta las pestañas **Resumen**, **Partidas** y **Detalles de la partida**

## Descarga

Una versión compilada se publica en la rama `dist`:

- [WtReplayStats-win-x64.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64.zip) —
  autónomo (~61 MB, sin necesidad de instalar .NET)
- [WtReplayStats-win-x64-light.zip](https://github.com/pixtolero/wt-replays-stats/raw/dist/WtReplayStats-win-x64-light.zip) —
  ligero (requiere el runtime .NET 8 Desktop)

Las versiones también se publican en la
[página de releases](https://github.com/pixtolero/wt-replays-stats/releases).

## Compilación

```
dotnet build
dotnet test
dotnet publish src/WtReplayStats/WtReplayStats.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

La CI de GitHub Actions compila, prueba y publica un `.exe` autónomo (artefacto
`WtReplayStats-win-x64`) en cada push a `main`.

## Cómo funciona

Las repeticiones de cliente `.wrpl` contienen, tras una cabecera fija, un bloque
de misión BLK y un bloque de resultados BLK (formato binario «FAT») con la
sección `uiScriptsData/playersInfo`: cada jugador aparece ahí con su equipo, su
país y su línea. Cada jugador tiene además un rango económico de línea (`mrank`), el que usa el matchmaking para el
modo jugado: el **BR de la línea** es `mrank / 3 + 1` (redondeado a 0,1). Ese rango es la media
redondeada de los dos mejores vehículos de la línea, no su máximo, y cada vehículo lleva también su
propio `mrank`. La base `brdb.json` (fórmula `economicRank / 3 + 1` del archivo `wpcost` del juego,
alineada con la versión **2.63.0.5** del datamine) solo sirve ya de repliegue para las repeticiones
antiguas sin `mrank`.

### Leer las diferencias de BR

Los BR individuales siguen la rejilla del juego (decimales `.0`, `.3`, `.7`).
Sin embargo, las **diferencias mostradas son medias** — por ejemplo, la media
de los BR de línea de los ~16 enemigos menos tu BR — por lo que pueden tomar
valores intermedios (+1.1, −0.6…) que no caen en la rejilla. Colores:
**verde** = downtier (enemigos más débiles de media), **rojo** = uptier,
gris = equilibrado (±0.05).

## Límites

- Las repeticiones de servidor (sin bloque de resultados) solo cuentan en el total.
- El «resultado» (victoria/derrota) corresponde al jugador que grabó la repetición.
- Los BR cambian con cada parche: usa el botón «Actualizar base de BR»
  (pestaña Acerca de) para recargar la base desde el datamine.

## Aviso y privacidad

- Proyecto no oficial: no está afiliado a Gaijin Entertainment ni cuenta con su respaldo.
  *War Thunder* es una marca de Gaijin Entertainment.
- La aplicación solo **lee** tus archivos de repetición locales: no modifica el juego ni se inyecta
  en su proceso. Consulta las condiciones de uso de Gaijin Entertainment: el uso de esta herramienta
  es responsabilidad tuya.
- Todo se procesa en local. Las únicas peticiones de red van a GitHub (comprobación de nueva versión,
  actualización de la base de BR).
- Los apodos de otros jugadores se muestran durante el análisis pero **nunca se guardan**:
  `history.json` solo contiene tus propias estadísticas.

## Licencias

- Código: MIT (ver `LICENSE`)
- Repeticiones de ejemplo (tests): de
  [wt_replay_decoder](https://github.com/llama-for3ver/wt_replay_decoder)
- Datos de BR: extraídos de los archivos del juego mediante el datamine
  público de [gszabi99](https://github.com/gszabi99/War-Thunder-Datamine)
