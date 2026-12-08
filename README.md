# GymRios

Panel de gestión de gimnasio para Windows. La demo permite administrar socios y membresías, registrar entradas y consultar pagos en colones costarricenses. Los cambios se mantienen en memoria hasta cerrar la aplicación.

![Resumen del gimnasio](GymRios-vista.png)

## Ejecutar la demo

En Windows, abre [la solución](WindowsFormsApp1.slnx) con Visual Studio 2026 y pulsa **F5**. Requiere la carga de trabajo **Desarrollo de escritorio de .NET** y el paquete de destino de .NET Framework 4.8.

## Recordatorios de cobro

En **Socios** o **Membresías**, pulsa **Recordar cobro** para revisar el aviso del socio o del titular de la familia. Puedes editar el asunto y el correo, usar `{nombre}`, `{vencimiento}` y `{monto}`, o conservar los cambios como predeterminados en tu perfil de Windows. **Enviar recordatorio** inicia el envío y GymRios muestra el resultado de cada canal.

En WhatsApp, puedes elegir otra plantilla ya aprobada por Meta. Si añades una nota, la plantilla que indiques en la pantalla debe tener cuatro parámetros posicionales. Los tres primeros siguen siendo nombre, fecha y monto. El cuarto recibe la nota editable. Si dejas la nota vacía, usa una plantilla de tres parámetros.

Configura estas variables de entorno en el equipo donde se ejecuta GymRios. Reinicia Visual Studio después de cambiarlas.

| Variable | Valor |
|---|---|
| `GYMRIOS_SMTP_HOST` | Servidor SMTP que admite STARTTLS |
| `GYMRIOS_SMTP_PORT` | Puerto SMTP. Predeterminado en `587` |
| `GYMRIOS_SMTP_FROM` | Dirección de correo del remitente |
| `GYMRIOS_SMTP_USER` y `GYMRIOS_SMTP_PASSWORD` | Credenciales SMTP, si el servidor requiere autenticación |
| `GYMRIOS_WHATSAPP_PHONE_ID` | Identificador del número emisor de WhatsApp Business |
| `GYMRIOS_WHATSAPP_TOKEN` | Token de Meta con permiso para enviar mensajes |
| `GYMRIOS_WHATSAPP_TEMPLATE` | Nombre de la plantilla aprobada de recordatorio |
| `GYMRIOS_WHATSAPP_TEMPLATE_BODY` | Texto exacto de esa plantilla, con `{{1}}`, `{{2}}`, `{{3}}` y, si aplica, `{{4}}`. Permite mostrar el mensaje completo en la vista previa. |
| `GYMRIOS_WHATSAPP_LANGUAGE` | Idioma exacto de la plantilla, por ejemplo `es` |
| `GYMRIOS_WHATSAPP_API_VERSION` | Versión de Graph API. Predeterminada en `v27.0` |

La plantilla de WhatsApp debe tener un cuerpo con tres parámetros posicionales en este orden. Nombre, fecha de vencimiento y monto. Por ejemplo, «Hola, {{1}}. Tu membresía de GymRios vence el {{2}}. El monto de renovación es {{3}}.»

## Membresías atrasadas

Una membresía pasa a **Desactivada** al cumplirse dos meses calendario desde su vencimiento. El estado se comparte con los integrantes del plan familiar. **Reactivar socio** o **Reactivar familia**, en la ficha, vuelve a habilitar el registro de entradas y da dos meses antes de una nueva desactivación. El vencimiento original se conserva. Registrar la renovación actualiza el vencimiento.

En **Socios** o **Membresías**, filtra por **Desactivada** y pulsa **Reactivar** en la fila. En la demo, Marco Villalobos empieza desactivado por atraso.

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
