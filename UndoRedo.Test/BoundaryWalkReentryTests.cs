// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.UndoRedo.Test;

using ktsu.UndoRedo.Models;
using ktsu.UndoRedo.Core.Services;
using static ktsu.UndoRedo.Test.HistoryTestSupport;

/// <summary>
/// A CommandUndone or CommandRedone handler that executes, undoes or redoes while UndoToSaveBoundaryAsync
/// is walking to a save point
/// </summary>
[TestClass]
public sealed class BoundaryWalkReentryTests
{
	private static DelegateCommand Add(List<string> document, string item) =>
		new($"add {item}", () => document.Add(item), () => document.Remove(item));

	private static string Descriptions(UndoRedoService service) => string.Join(",", service.Commands.Select(command => command.Description));

	[TestMethod]
	public async Task AHandlerThatExecutes_DuringAnUndoToTheSavePoint_RecordsItsCommandOnceTheWalkIsDone()
	{
		List<string> document = [];
		UndoRedoService service = Service(new UndoRedoOptions(AutoMergeCommands: false));
		service.MarkAsSaved();
		SaveBoundary boundary = service.SaveBoundaries[0];
		service.Execute(Add(document, "a"));
		service.Execute(Add(document, "b"));
		bool once = false;
		service.CommandUndone += (_, _) =>
		{
			if (!once)
			{
				once = true;
				service.Execute(Add(document, "x"));
			}
		};

		bool result = await service.UndoToSaveBoundaryAsync(boundary, navigateToLastChange: false).ConfigureAwait(false);

		Assert.IsTrue(result);
		Assert.AreEqual("x", string.Join(",", document));
		Assert.AreEqual("add x", Descriptions(service));
		Assert.AreEqual(0, service.CurrentPosition, "The handler's command is the one applied");
		Assert.IsFalse(service.CanRedo, "Nothing already applied is left to redo");
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		Assert.AreEqual(0, document.Count);
	}

	[TestMethod]
	public async Task AHandlerThatUndoes_DuringAnUndoToTheSavePoint_UndoesFromTheSavePoint()
	{
		List<string> document = [];
		UndoRedoService service = Service(new UndoRedoOptions(AutoMergeCommands: false));
		service.Execute(Add(document, "p"));
		service.MarkAsSaved();
		SaveBoundary boundary = service.SaveBoundaries[0];
		service.Execute(Add(document, "a"));
		service.Execute(Add(document, "b"));
		bool once = false;
		service.CommandUndone += (_, _) =>
		{
			if (!once)
			{
				once = true;
				service.Undo();
			}
		};

		bool result = await service.UndoToSaveBoundaryAsync(boundary, navigateToLastChange: false).ConfigureAwait(false);

		Assert.IsTrue(result);
		Assert.AreEqual(0, document.Count, "The walk reached the save point, then the handler undid p");
		Assert.AreEqual(-1, service.CurrentPosition);
		await service.RedoAsync(navigateToChange: false).ConfigureAwait(false);
		Assert.AreEqual("p", string.Join(",", document));
		Assert.AreEqual(0, service.CurrentPosition);
	}

	[TestMethod]
	public async Task AHandlerThatExecutes_DuringARedoToTheSavePoint_RecordsItsCommandOnceTheWalkIsDone()
	{
		List<string> document = [];
		UndoRedoService service = Service(new UndoRedoOptions(AutoMergeCommands: false));
		service.Execute(Add(document, "a"));
		service.Execute(Add(document, "b"));
		service.MarkAsSaved();
		SaveBoundary boundary = service.SaveBoundaries[0];
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		bool once = false;
		service.CommandRedone += (_, _) =>
		{
			if (!once)
			{
				once = true;
				service.Execute(Add(document, "x"));
			}
		};

		bool result = await service.UndoToSaveBoundaryAsync(boundary, navigateToLastChange: false).ConfigureAwait(false);

		Assert.IsTrue(result);
		Assert.AreEqual("a,b,x", string.Join(",", document));
		Assert.AreEqual("add a,add b,add x", Descriptions(service));
		Assert.AreEqual(2, service.CurrentPosition);
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		Assert.AreEqual(0, document.Count);
	}

	[TestMethod]
	public async Task AHandlerThatUndoes_DuringARedoToTheSavePoint_UndoesFromTheSavePoint()
	{
		List<string> document = [];
		UndoRedoService service = Service(new UndoRedoOptions(AutoMergeCommands: false));
		service.Execute(Add(document, "a"));
		service.Execute(Add(document, "b"));
		service.MarkAsSaved();
		SaveBoundary boundary = service.SaveBoundaries[0];
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		await service.UndoAsync(navigateToChange: false).ConfigureAwait(false);
		bool once = false;
		service.CommandRedone += (_, _) =>
		{
			if (!once)
			{
				once = true;
				service.Undo();
			}
		};

		bool result = await service.UndoToSaveBoundaryAsync(boundary, navigateToLastChange: false).ConfigureAwait(false);

		Assert.IsTrue(result);
		Assert.AreEqual("a", string.Join(",", document), "The walk reached the save point, then the handler undid b");
		Assert.AreEqual(0, service.CurrentPosition);
		await service.RedoAsync(navigateToChange: false).ConfigureAwait(false);
		Assert.AreEqual("a,b", string.Join(",", document));
		Assert.IsFalse(service.HasUnsavedChanges);
	}

	[TestMethod]
	public async Task StepEvents_AreRaisedInWalkOrder_BeforeStateChanged()
	{
		List<string> document = [];
		UndoRedoService service = Service(new UndoRedoOptions(AutoMergeCommands: false));
		service.MarkAsSaved();
		SaveBoundary boundary = service.SaveBoundaries[0];
		service.Execute(Add(document, "a"));
		service.Execute(Add(document, "b"));
		List<string> raised = [];
		service.CommandUndone += (_, e) => raised.Add($"{e.Command.Description}@{e.Position}");
		service.StateChanged += (_, _) => raised.Add("state");

		await service.UndoToSaveBoundaryAsync(boundary, navigateToLastChange: false).ConfigureAwait(false);

		Assert.AreEqual("add b@0,add a@-1,state", string.Join(",", raised));
	}
}
