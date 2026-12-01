# Módulos del API

Los contratos HTTP de los módulos se implementan mediante controladores MVC en `Controllers`, conservando el namespace y la responsabilidad del módulo correspondiente. Los módulos futuros usarán la misma denominación que Domain, Application e Infrastructure.

El API es el composition root: conecta interfaces de Application con implementaciones de Infrastructure y no contiene reglas de negocio. La configuración general del contenedor vive directamente en `Program.cs`.
