# La Última Ronda

El proyecto se abre con Unity 6000.5.5f1. La escena principal es Assets/0_0Scenes/LaUltimaRonda.unity.

Pulsa Play para mostrar el menú. Cada prueba presenta sus controles y espera a que se pulse CONTINUAR. Esc abre la pausa. En red local, la pausa corresponde al anfitrión.

Para mostrar el juego desde el editor, selecciona la pestaña Game y una relación de aspecto de 16:9.

## Versión de Windows

Se preparó el comando Tools > Generar version para presentar. La generación del ejecutable quedó pendiente porque se rechazó la solicitud de ejecución de Unity. Las carpetas anteriores de Builds contienen versiones antiguas.

Cuando se genere, el ejecutable estará en Builds/Presentacion/LaUltimaRonda.exe. Debe distribuirse la carpeta completa, con sus archivos de datos.

## Red local

Todos los equipos deben usar la misma versión actualizada. El anfitrión crea la sala y comparte el código. Los demás se unen desde Red local. Si no aparece la sala por código, pueden introducir la dirección IPv4 del anfitrión en el campo correspondiente.

## Estado de revisión

Se corrigió el borde de agresor que aparecía incorrectamente en las galletas de red local. Se actualizaron llamadas obsoletas y se diferenció el formato de red actual para evitar mezclar clientes antiguos.

Las pruebas anteriores dentro de Unity aprobaron mecánicas locales y comunicación entre un anfitrión y tres clientes en el mismo equipo. La compilación actual de los scripts terminó sin errores ni advertencias de C#.

Siguen pendientes las campañas completas manuales, la comprobación de toda la interfaz a diferentes resoluciones y las partidas entre dispositivos físicos. Consulta Logs/Revision-del-juego.md para el alcance de las pruebas.
