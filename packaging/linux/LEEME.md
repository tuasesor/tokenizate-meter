# Tokenízate-meter 2.0 para Linux

Para Ubuntu de 64 bits (Intel o AMD) con escritorio gráfico. No necesitas instalar .NET ni usar `sudo`.

**Estado:** compila, pero todavía no se ha probado en Linux.

## Antes de empezar

Necesitas Claude Code con la sesión iniciada en este equipo. Tokenízate-meter usa esa sesión para consultar tu uso.

## Probar sin instalar

En la carpeta descomprimida:

```sh
./Tokenizate2
```

## Instalar

```sh
tar -xzf tokenizate-meter-2.0.0-linux-x64.tar.gz
cd tokenizate-meter-2.0.0-linux-x64
./instalar.sh
```

Queda en `~/.local/share/tokenizate-meter` y aparece como **Tokenízate-meter** en tus aplicaciones. Para actualizar, cierra el programa, repite estos pasos con el paquete nuevo y ábrelo otra vez.

No arranca solo al iniciar sesión. Si lo quieres, actívalo en Ajustes → General → Iniciar con el sistema.

## Desinstalar

Cierra el programa y ejecuta:

```sh
~/.local/share/tokenizate-meter/desinstalar.sh
```

Tus ajustes se conservan en `~/.config/Tokenizate`. Para borrarlos también:

```sh
rm -r ~/.config/Tokenizate
```

El programa extrae sus bibliotecas en `~/.net/Tokenizate2`; esa carpeta también se puede borrar.

## Si algo falla

- **No abre:** ejecútalo desde una terminal para ver el error. Si menciona ICU, falta el paquete `libicu` de tu versión de Ubuntu; si menciona X11, ICE, SM o fontconfig, faltan `libx11-6`, `libice6`, `libsm6` o `libfontconfig1`.
- **No aparece el ícono junto al reloj:** depende del escritorio. El widget se muestra de todos modos.
- **No llegan los avisos:** usan `notify-send`, del paquete `libnotify-bin`.
