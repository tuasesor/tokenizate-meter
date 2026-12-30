# Tokenízate-meter 2 (en desarrollo)

La misma información que la 1.x en un solo widget hecho con [Avalonia](https://avaloniaui.net), para Windows, macOS y Linux. Vive en la rama `v2-avalonia`. En la PC del autor ya sustituye a la 1.3, que queda archivada en `publish/archivo`.

| Completo | Personalizado | Básico |
|---|---|---|
| ![Completo](completo-oscuro.png) | ![Personalizado](completo-personal.png) | ![Básico](basico-oscuro.png) |

*(Capturas con datos de ejemplo.)*

## Qué hace

- **Modo básico** (dígitos, sesión, semana y ritmo) y **modo completo** (además modelos, en qué lo usas y proyectos). Se cambia con el botón del encabezado.
- **Tamaño libre**: se estira o recorta desde cualquier borde o esquina y recuerda el tamaño de cada modo. Doble clic en la esquina inferior derecha ajusta la altura al contenido.
- **Áreas a tu gusto**: en Ajustes → Secciones cambias el orden, y el ojo oculta una sección completa o un dato suelto (la línea de ritmo, un modelo, un proyecto…). También con el ojo al pasar el mouse por el widget o con clic derecho sobre el dato.
- **Apariencia propia** (Ajustes → Apariencia): imagen de fondo PNG o JPG (rellenar, ajustar o mosaico, con velo para que se lea el texto) y colores de acento, fondo, texto y escala de %.
- **Imágenes por %**: tus imágenes en lugar del emoticón, con los tramos que quieras, y si quieres también en la bandeja.
- **Temas para compartir**: exporta o importa un archivo `.tokentheme`. Solo lleva apariencia: nunca equipos, proyectos, elementos ocultos ni rutas.
- Temas oscuro, claro y alto contraste; transparencia del fondo; español e inglés; fijar al frente.
- **Avisos del sistema** al 80, 95 y 100 %, y uno al día si vas arriba del ritmo. Se apagan en Ajustes → General. Si la 1.x está abierta, avisa ella y la 2 se queda callada.
- **Iniciar con el sistema** (apagado por defecto): registro de Windows, LaunchAgent en macOS o `~/.config/autostart` en Linux.
- Se puede usar junto a la 1.x: guarda sus ajustes aparte (`settings-v2.json`) y aprovecha la lectura de la 1.x en lugar de consultar otra vez.

## Pendiente

- Probar en Linux.
- macOS: queda sin probar y sin paquete por ahora; hace falta una Mac con macOS 14 o más nuevo.

## Sistemas

| | Windows | macOS | Linux |
|---|---|---|---|
| Estado | Probado | Compila, sin probar | Compila, sin probar |
| Sin fijar | Detrás de las ventanas | Ventana normal | Ventana normal |
| Avisos | Notificación de Windows | `osascript` | `notify-send` |
| Sesión de Claude Code | `~/.claude/.credentials.json` | Archivo o llavero (solo lectura; la CLI la renueva) | `~/.claude/.credentials.json` |

## Compilar

```powershell
dotnet publish src\Tokenizate.Avalonia -c Release -r win-x64 -o publish\v2
```

En lugar de `win-x64`: `osx-arm64` (Mac con chip M), `osx-x64` (Mac Intel) o `linux-x64`.

Para Linux, `sh scripts/empaquetar-linux.sh` arma en `publish/linux` el `.tar.gz` con ícono, acceso, instalador y LEEME.

`Tokenizate2 --offline` abre sin consultar nada; `--selftest` corre las pruebas; `--preview docs\v2 --demo` regenera las capturas.
