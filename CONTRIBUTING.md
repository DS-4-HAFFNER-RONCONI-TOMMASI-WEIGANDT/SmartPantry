# Flujo de contribución

## Ramas
- `main`: integración principal y estable; desde el TP03 sólo debe recibir cambios que compilen y superen las pruebas definidas.
- `stg`: rama de los trabajos prácticos de la cursada; no se usa en la entrega final.
- `prod`: versión aprobada para entrega o defensa.
- `feature/configuracion-inicial`: rama especial utilizada exclusivamente en el TP02.
- `feature/<numero-issue>-<descripcion-corta>`: convención para las capacidades posteriores al TP02.

## Flujo
1. Crear un único Issue para el trabajo y agregarlo al Project de la organización.
2. Actualizar `main` y crear desde allí la rama indicada por el TP.
3. Realizar commits pequeños y descriptivos, vinculándolos con el Issue cuando corresponda; por ejemplo, `docs: adaptar archivos iniciales (#1)`.
4. Abrir el PR contra `main`, completar la plantilla, incluir `Closes #N` y solicitar revisión a `@DS-4-HAFFNER-RONCONI-TOMMASI-WEIGANDT/reviewers`.
5. No hacer push directo a `main`, `stg` ni `prod`.
6. Para la entrega final, abrir un PR de `main` a `prod` y solicitar revisión al equipo docente `@DS-4-HAFFNER-RONCONI-TOMMASI-WEIGANDT/reviewers`. Las correcciones se integran por PR a `main` y actualizan el mismo PR final, que no se mergea sin la aprobación docente y el CI en verde.

## URL para crear un PR de funcionalidad
`https://github.com/DS-4-HAFFNER-RONCONI-TOMMASI-WEIGANDT/SmartPantry/compare/main...feature/<numero-issue>-<descripcion-corta>?expand=1`
