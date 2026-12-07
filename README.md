# GymRios

Panel de gestión de gimnasio para Windows. La demo permite administrar socios y membresías, registrar entradas y consultar pagos en colones costarricenses. Los cambios se mantienen en memoria hasta cerrar la aplicación.

![Resumen del gimnasio](GymRios-vista.png)

## Ejecutar la demo

En Windows, abre [la solución](WindowsFormsApp1.slnx) con Visual Studio 2026 y pulsa **F5**. Requiere la carga de trabajo **Desarrollo de escritorio de .NET** y el paquete de destino de .NET Framework 4.8.

## Trabajar en el proyecto

- **main** contiene la versión estable.
- **develop** reúne los cambios en desarrollo.
- Para una mejora, crea una rama desde develop y abre un pull request hacia develop. Cuando la versión esté lista, abre otro de develop hacia main.

Por ejemplo, para comenzar a trabajar en asistencia:

```sh
git switch develop
git pull --ff-only
git switch -c feat/asistencia
```

## Recuperar una versión

La etiqueta **v0.1.0** identifica la primera demo. Para trabajar sobre esa versión conservando el historial:

```sh
git switch -c recuperar-demo v0.1.0
```

Para hacer una copia independiente del historial, ejecuta `git bundle create ../GymRios.bundle --all` y guarda el archivo en otra ubicación. Puedes restaurarla con `git clone -b develop GymRios.bundle GymRios-restaurado`.
