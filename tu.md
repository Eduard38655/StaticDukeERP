# Clave de hoy

Cuando el usuario diga **“dame la clave de hoy”** o pida **“la clave de hoy”**, calcularla con esta regla:

```text
tarea0 + día actual del mes multiplicado por 2 (con 0 delante si el resultado es menor que 10) + 77 + número del día de la semana + 88
```

Para el número del día de la semana, comenzar con **domingo = 1**:

- Domingo: 1
- Lunes: 2
- Martes: 3
- Miércoles: 4
- Jueves: 5
- Viernes: 6
- Sábado: 7

Texto original proporcionado por el usuario:

```text
tarea0(diaACtual*2 < 10 : 0*cantidad? dia)77(mas dia iniciando domingio en 1)88
```
