namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Http;

    /// <summary>
    /// Reading request bodies: broken JSON, unknown fields and values of the wrong type.
    /// </summary>
    public static class RequestTests
    {
        private const string _Suite = "ServerRequests";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Request bodies", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Broken", "Only text that is no JSON object is invalidJson", ct => BrokenAsync()),
                ServerSuites.Case(_Suite, "Fields", "Fields are named as they were written, also inside lists and objects", ct => FieldsAsync()),
                ServerSuites.Case(_Suite, "Records", "The fields of a record may come back, others may not", ct => RecordsAsync()),
                ServerSuites.Case(_Suite, "Routes", "Every body of every route refuses unknown fields and wrong types by name", ct => RoutesAsync()),
                ServerSuites.Case(_Suite, "Nearest", "The nearest name is found, and nothing far away", ct => NearestAsync())
            });
        }

        private static ServerException Fails<T>(string body, string code, Type? record = null) where T : class
        {
            ServerException ret = CoreAssert.Throws<ServerException>(() => RequestReader.Read<T>(Encoding.UTF8.GetBytes(body), record), body);
            CoreAssert.Equal(code, ret.Code, body + ": " + ret.Message);
            return ret;
        }

        private static Task BrokenAsync()
        {
            foreach (string bad in new string[] { "", " ", "{", "{\"a\":}", "{'a':1}", "{} {}", "{\"a\":1,}", "[]", "null", "5", "\"x\"", new string('[', 100) }) CoreAssert.Equal(0, Fails<RunRequest>(bad, ErrorCodes.InvalidJson).Fields.Count, "there is no field to name");
            CoreAssert.True(Fails<RunRequest>("{\n  \"name\": }", ErrorCodes.InvalidJson).Message.Contains("line 2", StringComparison.Ordinal), "the place is named");
            CoreAssert.True(RequestReader.Read<RunRequest>(Encoding.UTF8.GetBytes("{}")).Name == null, "an empty object");
            return Task.CompletedTask;
        }

        private static Task FieldsAsync()
        {
            ServerException e = Fails<SuiteRequest>("{\"NAME\":5,\"files\":[{\"path\":\"a\"},{\"path\":true,\"contents\":\"x\"},7],\"other\":null}", ErrorCodes.ValidationFailed);
            CoreAssert.Equal("NAME:invalid files[1].path:invalid files[1].contents:unknown files[2]:invalid other:unknown", String.Join(" ", e.Fields.Select(f => f.Field + ":" + f.Code)), "every field");
            CoreAssert.True(e.Fields[2].Message.Contains("`content`", StringComparison.Ordinal), "a hint: " + e.Fields[2].Message);
            CoreAssert.Equal("selection", Fails<RunRequest>("{\"selection\":\"quick\"}", ErrorCodes.ValidationFailed).Fields.Single().Field, "text instead of a list");
            CoreAssert.Equal("labels.a b", Fails<RunRequest>("{\"labels\":{\"a b\":[]}}", ErrorCodes.ValidationFailed).Fields.Single().Field, "a value in a map");
            CoreAssert.Equal("tolerance", Fails<ComparisonRequest>("{\"tolerance\":\"0.1\"}", ErrorCodes.ValidationFailed).Fields.Single().Field, "a number as text");
            CoreAssert.Equal("maxTokens", Fails<JudgeRequestBody>("{\"maxTokens\":99999999999}", ErrorCodes.ValidationFailed).Fields.Single().Field, "a number that is too large for its type");
            ServerException secret = Fails<LoginRequest>("{\"password\":[\"hunter2\"]}", ErrorCodes.ValidationFailed);
            CoreAssert.True(!secret.Message.Contains("hunter2", StringComparison.Ordinal), "a value is not repeated");
            CoreAssert.Equal(100, Fails<RunRequest>("{" + String.Join(",", Enumerable.Range(0, 500).Select(i => "\"x" + i + "\":1")) + "}", ErrorCodes.ValidationFailed).Fields.Count, "a limit of problems");
            RunRequest good = RequestReader.Read<RunRequest>(Encoding.UTF8.GetBytes("{\"Name\":\"n\",\"selection\":null,\"labels\":{\"a\":\"b\"},\"settings\":{\"any\":[1]}}"));
            CoreAssert.True(good.Name == "n" && good.Selection == null && good.Labels!["a"] == "b" && good.Settings!.Value.GetProperty("any").GetArrayLength() == 1, "good values arrive");
            return Task.CompletedTask;
        }

        private static Task RecordsAsync()
        {
            Judge stored = new Judge { Name = "j", SubjectId = "sub_1", MaxTokens = 2000 };
            string whole = ServerJson.Serialize(stored);
            JudgeRequestBody read = RequestReader.Read<JudgeRequestBody>(Encoding.UTF8.GetBytes(whole), typeof(Judge));
            CoreAssert.True(read.Name == "j" && read.MaxTokens == 2000, "a whole record");
            CoreAssert.True(Fails<JudgeRequestBody>(whole, ErrorCodes.ValidationFailed).Fields.Any(f => f.Field == "createdUtc"), "only where a record comes back");
            JsonObject more = JsonNode.Parse(whole)!.AsObject();
            more["maxToken"] = 5;
            CoreAssert.Equal("maxToken", Fails<JudgeRequestBody>(more.ToJsonString(), ErrorCodes.ValidationFailed, typeof(Judge)).Fields.Single().Field, "a misspelled field beside them");
            CoreAssert.True(RequestReader.Read<JudgeRequestBody>(Encoding.UTF8.GetBytes("{\"tenantId\":\"ten_x\",\"name\":\"n\"}")).Name == "n", "a tenant is left out, as the contract says");
            return Task.CompletedTask;
        }

        private static Task RoutesAsync()
        {
            MethodInfo read = typeof(RequestReader).GetMethods().Single(m => m.Name == "Read" && m.GetParameters()[0].ParameterType == typeof(JsonElement));
            ServerException Refused(Type type, string body)
            {
                TargetInvocationException e = CoreAssert.Throws<TargetInvocationException>(() => read.MakeGenericMethod(type).Invoke(null, new object?[] { JsonDocument.Parse(body).RootElement, null }), type.Name + " " + body);
                return e.InnerException as ServerException ?? throw new InvalidOperationException(type.Name + " " + body + " gave " + e.InnerException);
            }
            List<Type> types = RouteTable.All.Where(r => r.BodyType != null).Select(r => r.BodyType!).Distinct().ToList();
            CoreAssert.True(types.Count > 30, "bodies found: " + types.Count);
            int fields = 0;
            foreach (Type type in types)
            {
                JsonTypeInfo info = ServerJson.Options.GetTypeInfo(type);
                if (info.Kind != JsonTypeInfoKind.Object) continue;
                CoreAssert.Equal("noSuchField", Refused(type, "{\"noSuchField\":1}").Fields.Single().Field, type.Name);
                foreach (JsonPropertyInfo property in info.Properties.Where(p => p.Set != null))
                {
                    JsonTypeInfo value = ServerJson.Options.GetTypeInfo(property.PropertyType);
                    if ((Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) == typeof(JsonElement)) continue;
                    fields++;
                    string wrong = value.Kind == JsonTypeInfoKind.Object || value.Kind == JsonTypeInfoKind.Dictionary ? "[]" : "{}";
                    ServerException e = Refused(type, "{\"" + property.Name + "\":" + wrong + "}");
                    CoreAssert.True(e.Code == ErrorCodes.ValidationFailed && e.Fields.Single().Field == property.Name && !e.Message.Contains("another type", StringComparison.Ordinal), type.Name + "." + property.Name + ": " + e.Message);
                }
            }
            CoreAssert.True(fields > 200, "fields checked: " + fields);
            return Task.CompletedTask;
        }

        private static Task NearestAsync()
        {
            List<string> known = new List<string> { "name", "selection", "tolerance", "id" };
            foreach (KeyValuePair<string, string?> item in new Dictionary<string, string?> { { "nmae", "name" }, { "selecton", "selection" }, { "tolerence", "tolerance" }, { "xy", null }, { "dimensions", null }, { "", null }, { new string('n', 5000), null } })
                CoreAssert.Equal(item.Value, NearestName.Find(item.Key, known), item.Key.Substring(0, Math.Min(20, item.Key.Length)));
            CoreAssert.Equal(null, NearestName.Find("a", new List<string>()), "nothing is known");
            CoreAssert.Throws<FieldException>(() => NearestName.Find("a", known, -1), "prefix");
            return Task.CompletedTask;
        }
    }
}
