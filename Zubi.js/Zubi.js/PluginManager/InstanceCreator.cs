using System.Reflection;

namespace Zubi.js.PluginManager
{

    internal static class InstanceCreator
    {
        /// <summary>
        /// Crea una instancia a partir de un array de argumentos en orden.
        /// </summary>
        public static object? Create(Type type, params object[] args)
        {
            if (args == null)
                args = Array.Empty<object>();

            var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

            // Filtrar constructores que puedan aceptar los args dados
            var candidates = constructors
                .Where(ctor => CanMatchConstructor(ctor, args))
                .ToList();

            if (!candidates.Any())
                throw new InvalidOperationException(
                    $"No se encontró un constructor apropiado en '{type.Name}' " +
                    $"con {args.Length} argumento(s) proporcionados.");

            // Elegir el mejor candidato
            var bestCtor = SelectBestConstructor(candidates, args);

            // Construir los argumentos finales
            var parameters = bestCtor.GetParameters();
            var finalArgs = new object?[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                var param = parameters[i];

                if (i < args.Length)
                {
                    // Argumento proporcionado: convertir al tipo esperado
                    finalArgs[i] = ConvertJsonToType(args[i], param.ParameterType, param.Name);
                }
                else if (param.IsOptional && param.HasDefaultValue)
                {
                    // Parámetro opcional sin argumento: usar valor por defecto
                    finalArgs[i] = param.DefaultValue;
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Falta el argumento obligatorio '{param.Name}' (índice {i}) " +
                        $"para el constructor de '{type.Name}'.");
                }
            }

            return bestCtor.Invoke(finalArgs);
        }

        /// <summary>
        /// Verifica si un constructor puede coincidir con los argumentos dados.
        /// Reglas:
        /// - Si args.Length > params.Length: no coincide (faltarían parámetros)
        /// - Si args.Length < params.Length: solo coincide si los parámetros extra son opcionales
        /// - Los tipos deben ser convertibles
        /// </summary>
        private static bool CanMatchConstructor(ConstructorInfo ctor, object[] args)
        {
            var parameters = ctor.GetParameters();
            int requiredParams = parameters.Count(p => !p.IsOptional);

            // Si nos pasan más argumentos que parámetros totales, no sirve
            if (args.Length > parameters.Length)
                return false;

            // Si nos faltan argumentos para los parámetros requeridos, no sirve
            if (args.Length < requiredParams)
                return false;

            // Verificar que los tipos sean convertibles para los args proporcionados
            for (int i = 0; i < args.Length; i++)
            {
                if (!CanConvertJson(args[i], parameters[i].ParameterType))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Selecciona el mejor constructor entre los candidatos.
        /// Estrategia:
        /// 1. Priorizar constructores con menos parámetros opcionales (más "ajustados")
        /// 2. Entre iguales, priorizar el que tenga más parámetros totales (más específico)
        /// </summary>
        private static ConstructorInfo SelectBestConstructor(
            List<ConstructorInfo> candidates, object[] args)
        {
            return candidates
                .OrderBy(ctor =>
                {
                    var parameters = ctor.GetParameters();
                    // Cuantos parámetros opcionales se están usando (sin arg proporcionado)
                    int unusedOptional = parameters.Skip(args.Length)
                        .Count(p => p.IsOptional && p.HasDefaultValue);
                    return unusedOptional;
                })
                .ThenByDescending(ctor => ctor.GetParameters().Length)
                .First();
        }

        /// <summary>
        /// Convierte un valor JSON al tipo esperado del parámetro.
        /// </summary>
        private static object? ConvertJsonToType(object jsonValue, Type targetType, string? paramName = null)
        {
            if (jsonValue == null)
            {
                if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null)
                    return null;

                string msg = string.IsNullOrEmpty(paramName)
                    ? $"Índice en el array"
                    : $"parámetro '{paramName}'";
                throw new InvalidOperationException(
                    $"No se puede convertir null a {targetType.Name} en {msg}.");
            }

            var sourceType = jsonValue.GetType();

            // Si ya es del tipo correcto, devolver directo
            if (targetType.IsInstanceOfType(jsonValue))
                return jsonValue;

            // ── JsonObject (diccionario) a tipo complejo ──
            if (jsonValue is IDictionary<string, object> jsonObject && !targetType.IsPrimitive &&
                targetType != typeof(string) && targetType != typeof(DateTime) &&
                targetType != typeof(Guid))
            {
                return ConvertJsonObjectToType(jsonObject, targetType);
            }

            // ── Array JSON a List<T> o array .NET ──
            if (jsonValue is System.Collections.IList jsonList &&
                (targetType.IsArray || (targetType.IsGenericType &&
                 targetType.GetGenericTypeDefinition() == typeof(List<>))))
            {
                return ConvertJsonArrayToList(jsonList, targetType);
            }

            // ── Conversión primitiva ──
            try
            {
                if (targetType == typeof(bool) || targetType == typeof(bool?))
                {
                    if (jsonValue is string s)
                        return bool.Parse(s);
                    return Convert.ToBoolean(jsonValue, null);
                }

                if (targetType == typeof(string))
                    return jsonValue.ToString();

                if (targetType == typeof(DateTime) || targetType == typeof(DateTime?))
                {
                    if (jsonValue is string dateStr)
                        return DateTime.Parse(dateStr);
                    return Convert.ChangeType(jsonValue, typeof(DateTime));
                }

                if (targetType == typeof(Guid) || targetType == typeof(Guid?))
                    return Guid.Parse(jsonValue.ToString() + "");

                // Tipos numéricos
                Type underlying = targetType.IsGenericType && Nullable.GetUnderlyingType(targetType) != null
                    ? Nullable.GetUnderlyingType(targetType)!
                    : targetType;

                if (underlying.IsPrimitive || underlying == typeof(decimal))
                {
                    return Convert.ChangeType(jsonValue, underlying);
                }

                // Intento genérico
                if (targetType.IsGenericType && Nullable.GetUnderlyingType(targetType) != null)
                {
                    return Convert.ChangeType(jsonValue, Nullable.GetUnderlyingType(targetType)!);
                }

                return Convert.ChangeType(jsonValue, targetType);
            }
            catch (Exception ex)
            {
                string msg = string.IsNullOrEmpty(paramName)
                    ? $"Índice en el array"
                    : $"parámetro '{paramName}'";
                throw new InvalidOperationException(
                    $"No se puede convertir '{jsonValue}' ({sourceType.Name}) a '{targetType.Name}' " +
                    $"en {msg}.", ex);
            }
        }

        /// <summary>
        /// Convierte un JsonObject a un objeto .NET complejo.
        /// Busca FromJson, Parse, constructor sin parámetros + propiedades, o constructor con parámetros.
        /// </summary>
        private static object? ConvertJsonObjectToType(IDictionary<string, object> jsonObject, Type targetType)
        {
            // 1. Buscar método FromJson
            var fromJsonMethod = targetType.GetMethod("FromJson", new[] { typeof(IDictionary<string, object>) });
            if (fromJsonMethod != null)
                return fromJsonMethod.Invoke(null, new[] { jsonObject });

            // 2. Buscar método Parse (si el jsonObject tiene una sola clave "__value")
            var parseMethod = targetType.GetMethod("Parse", new[] { typeof(string) });
            if (parseMethod != null && jsonObject.Count == 1 && jsonObject.TryGetValue("__value", out var val))
                return parseMethod.Invoke(null, new[] { val?.ToString() });

            // 3. Constructor sin parámetros + establecer propiedades
            var defaultCtor = targetType.GetConstructor(Type.EmptyTypes);
            if (defaultCtor != null)
            {
                var instance = Activator.CreateInstance(targetType);
                if (instance is null)
                    return null;

                SetProperties(instance, jsonObject, targetType);
                return instance;
            }

            // 4. Constructor con parámetros que coincidan con las claves del JSON
            var constructors = targetType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            foreach (var ctor in constructors)
            {
                var parameters = ctor.GetParameters();
                var args = new object?[parameters.Length];
                bool allMatch = true;

                for (int i = 0; i < parameters.Length; i++)
                {
                    var param = parameters[i];
                    if (jsonObject.TryGetValue(param.Name ?? string.Empty, out var jsonVal))
                    {
                        args[i] = ConvertJsonToType(jsonVal, param.ParameterType, param.Name);
                    }
                    else if (param.IsOptional && param.HasDefaultValue)
                    {
                        args[i] = param.DefaultValue;
                    }
                    else
                    {
                        allMatch = false;
                        break;
                    }
                }

                if (allMatch)
                    return Activator.CreateInstance(targetType, ctor, args);
            }

            throw new InvalidOperationException(
                $"No se puede crear una instancia de '{targetType.Name}' " +
                $"desde JsonObject con claves: [{string.Join(", ", jsonObject.Keys)}].");
        }

        /// <summary>
        /// Establece propiedades de un objeto a partir de un JsonObject.
        /// </summary>
        private static void SetProperties(object instance,
            IDictionary<string, object> jsonObject, Type targetType)
        {
            foreach (var kvp in jsonObject)
            {
                var property = targetType.GetProperty(
                    kvp.Key,
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

                if (property != null && property.SetMethod != null)
                {
                    var value = ConvertJsonToType(kvp.Value, property.PropertyType, kvp.Key);
                    property.SetValue(instance, value);
                }
            }
        }

        /// <summary>
        /// Convierte un array JSON a List<T> o array .NET.
        /// </summary>
        private static object ConvertJsonArrayToList(System.Collections.IList jsonList, Type targetType)
        {
            Type itemType;

            if (targetType.IsArray)
                itemType = targetType.GetElementType()!;
            else if (targetType.IsGenericType &&
                     targetType.GetGenericTypeDefinition() == typeof(List<>))
                itemType = targetType.GetGenericArguments()[0];
            else
                throw new InvalidOperationException(
                    $"Tipo de lista no soportado: {targetType.Name}.");

            var listType = typeof(List<>).MakeGenericType(itemType);
            var list = Activator.CreateInstance(listType)!;
            var addMethod = listType.GetMethod("Add");

            foreach (var item in jsonList)
            {
                var convertedItem = ConvertJsonToType(item, itemType);
                addMethod?.Invoke(list, new[] { convertedItem });
            }

            return list;
        }

        /// <summary>
        /// Verifica si un valor JSON puede convertirse al tipo esperado.
        /// </summary>
        private static bool CanConvertJson(object jsonValue, Type targetType)
        {
            if (jsonValue == null)
                return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;

            if (targetType.IsInstanceOfType(jsonValue))
                return true;

            // JsonObject a tipo complejo
            if (jsonValue is IDictionary<string, object> && !targetType.IsPrimitive &&
                targetType != typeof(string))
                return true;

            // Array a List
            if (jsonValue is System.Collections.IList &&
                (targetType.IsArray || (targetType.IsGenericType &&
                 targetType.GetGenericTypeDefinition() == typeof(List<>))))
                return true;

            // Primitivos
            try
            {
                if (targetType == typeof(bool) || targetType == typeof(bool?) ||
                    targetType == typeof(int) || targetType == typeof(int?) ||
                    targetType == typeof(long) || targetType == typeof(long?) ||
                    targetType == typeof(double) || targetType == typeof(double?) ||
                    targetType == typeof(float) || targetType == typeof(float?) ||
                    targetType == typeof(decimal) || targetType == typeof(decimal?) ||
                    targetType == typeof(string) || targetType == typeof(DateTime) ||
                    targetType == typeof(DateTime?) || targetType == typeof(Guid) ||
                    targetType == typeof(Guid?))
                {
                    ConvertJsonToType(jsonValue, targetType);
                    return true;
                }
            }
            catch
            {
                return false;
            }

            return false;
        }
    }
}