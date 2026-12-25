namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Passes null for every parameter and property of an assembly that does not allow it, one at a time, and reports those
    /// that do not refuse it by name. The other arguments are empty objects, so a method that starts to work before it has
    /// checked its arguments is found too. Uses reflection, so only hosts with a JIT can run it.
    /// </summary>
    [RequiresUnreferencedCode("Looks at every type of an assembly.")]
    [RequiresDynamicCode("Creates stand-ins for interfaces and delegates.")]
    public static class NullSweep
    {
        private const string _Accepted = "accepted";

        /// <summary>
        /// Check the public methods and constructors of the public types.
        /// </summary>
        /// <param name="assembly">Assembly. Not null.</param>
        /// <param name="skip">Leave out a method, for example an entry point. Not null.</param>
        /// <param name="tried">Number of parameters tried.</param>
        /// <returns>Parameters that accept null or fail in another way, as Type.Method(parameter): what happened.</returns>
        public static List<string> Parameters(Assembly assembly, Func<MethodBase, bool> skip, out int tried)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            ArgumentNullException.ThrowIfNull(skip);
            List<string> bad = new List<string>();
            tried = 0;
            NullabilityInfoContext nullability = new NullabilityInfoContext();
            BindingFlags all = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (Type type in Types(assembly))
            {
                foreach (MethodBase raw in type.GetMethods(all).Where(m => !m.IsSpecialName && !m.IsAbstract).Cast<MethodBase>().Concat(type.IsAbstract ? Array.Empty<ConstructorInfo>() : type.GetConstructors()))
                {
                    if (skip(raw) || raw.Name == "Equals") continue;
                    MethodBase? method = Close(raw);
                    if (method == null) throw new InvalidOperationException("No type arguments fit " + type.Name + "." + raw.Name + ".");
                    ParameterInfo[] parameters = method.GetParameters();
                    // The annotations are on the open method.
                    ParameterInfo[] annotated = raw.GetParameters();
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        if (parameters[i].ParameterType.IsValueType || parameters[i].IsOut || annotated[i].ParameterType.IsGenericParameter) continue;
                        if (nullability.Create(annotated[i]).WriteState != NullabilityState.NotNull) continue;
                        object?[] args = parameters.Select(p => Dummy(p.ParameterType)).ToArray();
                        args[i] = null;
                        tried++;
                        string? problem = Try(method, method.IsStatic || method.IsConstructor ? null : New(method.DeclaringType!), args, parameters[i].Name!);
                        if (problem != null) bad.Add(type.Name + "." + raw.Name + "(" + parameters[i].Name + "): " + problem);
                    }
                }
            }
            return bad;
        }

        /// <summary>
        /// Check the setters of properties, public or internal, of all types.
        /// </summary>
        /// <param name="assembly">Assembly. Not null.</param>
        /// <param name="tried">Number of properties tried.</param>
        /// <returns>Properties that accept null, as Type.Property: what happened.</returns>
        public static List<string> Properties(Assembly assembly, out int tried)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            List<string> bad = new List<string>();
            tried = 0;
            NullabilityInfoContext nullability = new NullabilityInfoContext();
            BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (Type type in assembly.GetTypes().Where(t => t.IsClass && !t.ContainsGenericParameters && !Generated(t)))
            {
                foreach (PropertyInfo p in type.GetProperties(all))
                {
                    MethodInfo? set = p.SetMethod;
                    if (set == null || set.IsPrivate || set.IsAbstract || p.PropertyType.IsValueType || p.GetIndexParameters().Length > 0 || Generated(p)) continue;
                    if (nullability.Create(p).WriteState != NullabilityState.NotNull) continue;
                    tried++;
                    object? target = set.IsStatic ? null : New(type);
                    object? before = set.IsStatic && p.CanRead ? p.GetValue(null) : null;
                    string? problem = Try(set, target, new object?[] { null }, null);
                    // A setter may also put its default in the place of null. Then the property never holds null.
                    if (problem == _Accepted && p.GetMethod != null && p.GetValue(target) != null) problem = null;
                    if (set.IsStatic && before != null) p.SetValue(null, before);
                    if (problem != null) bad.Add(type.Name + "." + p.Name + ": " + problem);
                }
            }
            return bad;
        }

        private static IEnumerable<Type> Types(Assembly assembly)
        {
            return assembly.GetExportedTypes().Where(t => t.IsClass && !typeof(Delegate).IsAssignableFrom(t) && !t.ContainsGenericParameters && !Generated(t));
        }

        private static bool Generated(MemberInfo member)
        {
            for (MemberInfo? m = member; m != null; m = m.DeclaringType)
                if (m.IsDefined(typeof(CompilerGeneratedAttribute), false) || m.IsDefined(typeof(System.CodeDom.Compiler.GeneratedCodeAttribute), false)) return true;
            return false;
        }

        private static MethodBase? Close(MethodBase method)
        {
            if (!method.ContainsGenericParameters) return method;
            // A constraint can name a type of another assembly, whose subclasses are there too.
            IEnumerable<Assembly> assemblies = method.GetGenericArguments().SelectMany(g => g.GetGenericParameterConstraints()).Select(c => c.Assembly).Prepend(method.DeclaringType!.Assembly).Distinct();
            foreach (Type candidate in new Type[] { typeof(object), typeof(string), typeof(DayOfWeek), typeof(int) }.Concat(assemblies.SelectMany(a => a.GetTypes()).Where(t => t.IsClass && !t.IsAbstract && !t.ContainsGenericParameters)))
            {
                try
                {
                    return ((MethodInfo)method).MakeGenericMethod(method.GetGenericArguments().Select(a => candidate).ToArray());
                }
                catch (ArgumentException)
                {
                    // The candidate does not meet a constraint.
                }
            }
            return null;
        }

        private static object New(Type type)
        {
            // What an abstract class declares is called on one of its subclasses.
            if (type.IsAbstract) type = type.Assembly.GetTypes().FirstOrDefault(t => type.IsAssignableFrom(t) && !t.IsAbstract && !t.ContainsGenericParameters) ?? throw new InvalidOperationException("No class derives from " + type.Name + ".");
            object ret = RuntimeHelpers.GetUninitializedObject(type);
            GC.SuppressFinalize(ret);
            return ret;
        }

        private static string? Try(MethodBase method, object? target, object?[] args, string? name)
        {
            try
            {
                object? result = method is ConstructorInfo constructor ? constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, args, null) : method.Invoke(target, BindingFlags.DoNotWrapExceptions, null, args, null);
                if (result is ValueTask pending) result = pending.AsTask();
                if (result is Task task && !task.Wait(TimeSpan.FromSeconds(10))) return "still at work after 10 seconds";
                if (result is System.Collections.IEnumerable sequence && !(result is string)) foreach (object? item in sequence) break;
                return _Accepted;
            }
            catch (AggregateException e)
            {
                return Judge(e.InnerExceptions[0], name);
            }
            catch (Exception e)
            {
                return Judge(e, name);
            }
        }

        private static string? Judge(Exception e, string? name)
        {
            // A setter has one value, so any refusal is about it. A setting of a run is refused as bad configuration.
            if (name == null && e is WaffleConfigurationException) return null;
            if (e is ArgumentException refused && (name == null || String.Equals(refused.ParamName, name, StringComparison.OrdinalIgnoreCase) || refused.Message.StartsWith(name + " is required", StringComparison.Ordinal))) return null;
            return e.GetType().Name + " " + e.Message.Split('\n')[0] + (e is NullReferenceException ? " at " + e.StackTrace?.Split('\n')[0].Trim() : "");
        }

        private static object? Dummy(Type type)
        {
            if (type.IsByRef) type = type.GetElementType()!;
            if (type == typeof(string)) return "x";
            if (type == typeof(Type)) return typeof(string);
            if (type.IsArray) return Array.CreateInstance(type.GetElementType()!, 0);
            if (typeof(Delegate).IsAssignableFrom(type)) return Stub(type);
            if (type.IsInterface)
            {
                Type? item = type.IsGenericType ? type.GetGenericArguments()[0] : null;
                if (item != null && type.IsAssignableFrom(item.MakeArrayType())) return Array.CreateInstance(item, 0);
                return typeof(DispatchProxy).GetMethod(nameof(DispatchProxy.Create), 2, Type.EmptyTypes)!.MakeGenericMethod(type, typeof(NullProxy)).Invoke(null, null);
            }
            // A span cannot be boxed. Null stands for an empty one.
            if (type.IsByRefLike) return null;
            if (type.IsValueType) return Nullable.GetUnderlyingType(type) != null ? null : type == typeof(int) ? 200 : type == typeof(long) ? 1L : Activator.CreateInstance(type);
            if (type.IsAbstract) type = type.Assembly.GetTypes().FirstOrDefault(t => type.IsAssignableFrom(t) && !t.IsAbstract && !t.ContainsGenericParameters) ?? type;
            if (type.IsAbstract) return type == typeof(System.IO.TextWriter) ? System.IO.TextWriter.Null : type == typeof(System.IO.TextReader) ? System.IO.TextReader.Null : type == typeof(System.IO.Stream) ? System.IO.Stream.Null : null;
            if (type.GetConstructor(Type.EmptyTypes) != null) return Activator.CreateInstance(type);
            return New(type);
        }

        private static Delegate Stub(Type type)
        {
            MethodInfo invoke = type.GetMethod("Invoke")!;
            ParameterExpression[] parameters = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
            return Expression.Lambda(type, Expression.Default(invoke.ReturnType), parameters).Compile();
        }
    }
}
