namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Tools that read and write task packs. None of them starts a command of a pack.
    /// </summary>
    internal static class PackTools
    {
        private const string _Group = "Catalog";
        private const int _MaxPath = 512;
        private const string _Task = "The whole task: title, prompt, grader (type command, mutation, byteComparison, seededSet or rubric, with its fields), and optionally system, attachments, setup, toolchain, timeoutSeconds, reference, labels and difficulty. The names are those of waffle-pack.json, except that the JSON Schema of an answer is text in outputSchemaJson. waffle_get_pack_task returns working examples.";
        private const string _Pack = "What the pack says about itself, whole: id, name, domain, description, environment, fixture, toolchain, checks and verdicts, as waffle_get_pack returns it in pack. A field that is left out is removed.";
        private const string _Files = "Text files to write, content by path. Files that are not named stay.";
        private const string _Tenant = "Tenant for the new pack. Only a system administrator of a server with several tenants needs it.";
        private const string _Remove = "Paths of files to delete.";

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_get_pack", "Get a task pack", RoleEnum.Viewer,
                "Returns a task pack for people: its values, its tasks, the names of its files, every command that a runner would start for it, the runners that approved it, and what is wrong with it. Keep packHash for a change.",
                new List<McpParameter> { McpParameter.Id("packId", "Pack, from waffle_enumerate_packs.") },
                async call => McpShape.Object(await call.Services.Packs.ReadAsync(call.Caller, call.Id("packId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_get_pack_task", "Get a task of a pack", RoleEnum.Viewer,
                "Returns one task of a pack: its definition, the files it uses, what is wrong with it, and whether it can be changed.",
                new List<McpParameter> { McpParameter.Id("packId", "Pack, from waffle_enumerate_packs."), McpParameter.Text("taskId", "Task, from waffle_get_pack.", TestLimits.MaxName, true) },
                async call => McpShape.Object(await call.Services.Packs.ReadTaskAsync(call.Caller, call.Id("packId"), call.Id("taskId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_get_pack_file", "Get a file of a pack", RoleEnum.Viewer,
                "Returns the text of one file of a pack. The text is null for a file that is no text or is longer than 1,000,000 bytes.",
                new List<McpParameter> { McpParameter.Id("packId", "Pack, from waffle_enumerate_packs."), McpParameter.Text("path", "Path, from the files of waffle_get_pack.", _MaxPath, true) },
                async call => McpShape.Object(await call.Services.Packs.ReadFileAsync(call.Caller, call.Id("packId"), call.Id("path"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_check_pack", "Check a pack or a task", RoleEnum.Viewer,
                "Tries values of a pack or a task without storing them: problems with their place, and warnings. With a reply it also compares that text with the expected findings of a seededSet check. Starts no command and calls no model.",
                new List<McpParameter>
                {
                    McpParameter.Json("task", _Task),
                    McpParameter.Json("pack", _Pack),
                    McpParameter.Id("packId", "Stored pack that the draft belongs to. Without it the draft is tried alone.", false),
                    McpParameter.Text("taskId", "Task that task replaces. Leave it out for a new one.", TestLimits.MaxName),
                    McpParameter.Map("files", _Files, FileSet.MaxFiles, TestLimits.MaxText),
                    McpParameter.Texts("removeFiles", _Remove, FileSet.MaxFiles, _MaxPath),
                    McpParameter.Text("reply", "An answer to compare with the expected findings and verdicts.", TestLimits.MaxText)
                },
                async call =>
                {
                    PackCheckRequest request = call.To<PackCheckRequest>("files", "removeFiles");
                    request.Files = Edits(call);
                    return McpShape.Object(await call.Services.Packs.CheckAsync(call.Caller, request, call.Token).ConfigureAwait(false));
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
            yield return new McpTool(_Group, "waffle_copy_pack", "Copy a task pack", RoleEnum.TenantAdministrator,
                "Copies a pack, also one that ships with Waffle, so that the copy can be changed and run. The files are the same byte for byte, so a runner that approved the pack also takes the copy, until it is changed.",
                new List<McpParameter> { McpParameter.Id("packId", "Pack, from waffle_enumerate_packs with origin all."), McpParameter.Text("name", "Name of the copy. Default: the name of the pack.", 128), McpParameter.Id("tenantId", _Tenant, false) },
                async call => McpShape.Object(await call.Services.Packs.CopyAsync(await CallerAsync(call).ConfigureAwait(false), call.Id("packId"), call.To<PackCopyRequest>("packId", "tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_create_pack", "Create a task pack", RoleEnum.TenantAdministrator,
                "Makes a pack without tasks. Add tasks with waffle_create_pack_task. A run can use the pack when it has a task and a runner approved it.",
                new List<McpParameter> { McpParameter.Text("name", "Name of the pack, also in reports.", 128, true), McpParameter.Text("description", "What its tasks are about, for the list of packs.", 1024), McpParameter.Id("tenantId", _Tenant, false) },
                async call =>
                {
                    PackRequest request = call.To<PackRequest>("tenantId");
                    request.Files = new List<UploadFile>();
                    return McpShape.Object(await call.Services.Catalog.CreatePackAsync(await CallerAsync(call).ConfigureAwait(false), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_pack", "Change a task pack", RoleEnum.TenantAdministrator,
                "Changes the values, the order of the tasks or the files of an own pack. The pack gets another hash, so the owner of a runner has to approve it again before a run can use it.",
                new List<McpParameter>
                {
                    McpParameter.Id("packId", "Own pack, from waffle_enumerate_packs."),
                    McpParameter.Text("packHash", "packHash from waffle_get_pack. The call fails when the pack changed since.", 256, true),
                    McpParameter.Json("pack", _Pack),
                    McpParameter.Text("name", "Display name of the record.", 128),
                    McpParameter.Text("description", "Description of the record.", 1024),
                    McpParameter.Texts("taskOrder", "Every task id in the new order.", TestLimits.MaxItems, TestLimits.MaxName),
                    McpParameter.Map("files", _Files, FileSet.MaxFiles, TestLimits.MaxText),
                    McpParameter.Texts("removeFiles", _Remove, FileSet.MaxFiles, _MaxPath)
                },
                async call =>
                {
                    PackChangeRequest request = call.To<PackChangeRequest>("packId", "files", "removeFiles");
                    request.Files = Edits(call);
                    return McpShape.Object(await call.Services.Packs.UpdateAsync(call.Caller, call.Id("packId"), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState, ErrorCodes.UploadInvalid }
            };
            yield return new McpTool(_Group, "waffle_create_pack_task", "Create a task", RoleEnum.TenantAdministrator,
                "Adds a task to an own pack. Without an id the server makes one from the title. Refuses a task with problems, so try it with waffle_check_pack first. Runners have to approve the pack again.",
                new List<McpParameter>
                {
                    McpParameter.Id("packId", "Own pack, from waffle_enumerate_packs."),
                    McpParameter.Json("task", _Task, true),
                    McpParameter.Map("files", _Files, FileSet.MaxFiles, TestLimits.MaxText)
                },
                async call =>
                {
                    PackTaskRequest request = call.To<PackTaskRequest>("packId", "files");
                    request.Files = Edits(call);
                    return McpShape.Object(await call.Services.Packs.CreateTaskAsync(call.Caller, call.Id("packId"), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState, ErrorCodes.UploadInvalid }
            };
            yield return new McpTool(_Group, "waffle_copy_pack_task", "Copy a task", RoleEnum.TenantAdministrator,
                "Copies a task of an own pack to the end of the same pack, with files of its own.",
                new List<McpParameter> { McpParameter.Id("packId", "Own pack, from waffle_enumerate_packs."), McpParameter.Text("taskId", "Task, from waffle_get_pack.", TestLimits.MaxName, true), McpParameter.Text("title", "Title of the copy. Default: the title of the task.", 1024) },
                async call => McpShape.Object(await call.Services.Packs.CopyTaskAsync(call.Caller, call.Id("packId"), call.Id("taskId"), call.To<PackTaskCopyRequest>("packId", "taskId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState }
            };
            yield return new McpTool(_Group, "waffle_update_pack_task", "Change a task", RoleEnum.TenantAdministrator,
                "Replaces a task of an own pack. Send the whole task as waffle_get_pack_task returned it, with your changes. Fields you leave out are removed. Runners have to approve the pack again.",
                new List<McpParameter>
                {
                    McpParameter.Id("packId", "Own pack, from waffle_enumerate_packs."),
                    McpParameter.Text("taskId", "Task, from waffle_get_pack.", TestLimits.MaxName, true),
                    McpParameter.Text("packHash", "packHash from waffle_get_pack_task. The call fails when the pack changed since.", 256, true),
                    McpParameter.Json("task", _Task, true),
                    McpParameter.Map("files", _Files, FileSet.MaxFiles, TestLimits.MaxText),
                    McpParameter.Texts("removeFiles", _Remove, FileSet.MaxFiles, _MaxPath)
                },
                async call =>
                {
                    PackTaskRequest request = call.To<PackTaskRequest>("packId", "taskId", "files", "removeFiles");
                    request.Files = Edits(call);
                    return McpShape.Object(await call.Services.Packs.UpdateTaskAsync(call.Caller, call.Id("packId"), call.Id("taskId"), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState, ErrorCodes.UploadInvalid }
            };
            yield return new McpTool(_Group, "waffle_delete_pack_task", "Delete a task", RoleEnum.TenantAdministrator,
                "Deletes a task from an own pack. It cannot be brought back. Results of runs that used it stay.",
                new List<McpParameter>
                {
                    McpParameter.Id("packId", "Own pack, from waffle_enumerate_packs."),
                    McpParameter.Text("taskId", "Task, from waffle_get_pack.", TestLimits.MaxName, true),
                    McpParameter.Text("packHash", "packHash from waffle_get_pack. The call fails when the pack changed since.", 256, true),
                    McpParameter.Flag("deleteFiles", "Whether files that only this task uses are deleted too.", false)
                },
                async call =>
                {
                    await call.Services.Packs.DeleteTaskAsync(call.Caller, call.Id("packId"), call.Id("taskId"), call.Id("packHash"), call.Flag("deleteFiles"), call.Token).ConfigureAwait(false);
                    return new JsonObject { ["id"] = call.Id("taskId"), ["deleted"] = true };
                })
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState }
            };
        }

        /// <summary>The caller, limited to the tenant that a system administrator chose.</summary>
        private static async Task<Caller> CallerAsync(McpCall call)
        {
            string? tenantId = call.Text("tenantId");
            if (String.IsNullOrWhiteSpace(tenantId)) return call.Caller;
            Caller ret = call.Caller.InTenant(tenantId);
            if (call.Caller.IsSystemAdministrator && await call.Services.Database.Tenants.ReadAsync(TenantScope.All, tenantId, call.Token).ConfigureAwait(false) == null) throw new ServerException(ErrorCodes.TenantNotFound, "No such tenant.");
            return ret;
        }

        private static List<PackFileEdit>? Edits(McpCall call)
        {
            List<PackFileEdit> ret = new List<PackFileEdit>();
            if (call.Arguments["removeFiles"] is JsonArray removed) ret.AddRange(removed.Select(p => new PackFileEdit { Path = p!.GetValue<string>(), Delete = true }));
            if (call.Arguments["files"] is JsonObject written) ret.AddRange(written.Select(f => new PackFileEdit { Path = f.Key, Content = f.Value!.GetValue<string>() }));
            return ret.Count < 1 ? null : ret;
        }
    }
}
