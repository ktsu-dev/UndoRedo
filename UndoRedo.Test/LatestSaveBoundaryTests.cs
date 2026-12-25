// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.UndoRedo.Test;

using ktsu.UndoRedo.Models;
using ktsu.UndoRedo.Core.Services;
using static ktsu.UndoRedo.Test.HistoryTestSupport;

/// <summary>
/// Which save boundary matches what is on disk: the target of "revert to the last save point"
/// </summary>
[TestClass]
public sealed class LatestSaveBoundaryTests
{
	[TestMethod]
	public void NothingSaved_HasNoLatestSaveBoundary()
	{
		UndoRedoService service = Service();
		service.Execute(Increment(new StrongBox<int>(0)));

		Assert.IsNull(service.LatestSaveBoundary);
	}

	[TestMethod]
	public void RevertingToTheLatestSave_AfterMoreEdits_LeavesNothingUnsaved()
	{
		StrongBox<int> value = new(0);
		UndoRedoService service = Service();
		service.Execute(Increment(value, "a"));
		service.MarkAsSaved("s0");
		service.Execute(Increment(value, "b"));
		service.MarkAsSaved("s1");
		service.Execute(Increment(value, "c"));

		SaveBoundary? latest = service.LatestSaveBoundary;

		Assert.IsNotNull(latest);
		Assert.AreEqual("s1", latest.Description);
		Assert.IsTrue(service.UndoToSaveBoundaryAsync(latest).GetAwaiter().GetResult());
		Assert.AreEqual(2, value.Value);
		Assert.IsFalse(service.HasUnsavedChanges);
	}

	[TestMethod]
	public void ReSavingAnOlderBoundary_MakesItTheLatest()
	{
		UndoRedoService service = Service();
		service.Execute(Increment(new StrongBox<int>(0), "a"));
		service.MarkAsSaved("s0");
		service.Execute(Increment(new StrongBox<int>(0), "b"));
		service.MarkAsSaved("s1");
		service.Undo();
		service.MarkAsSaved("s0 again");

		Assert.AreEqual(0, service.LatestSaveBoundary?.Position);
		Assert.AreEqual("s0 again", service.LatestSaveBoundary?.Description);
	}

	[TestMethod]
	public void BranchingAwayTheLatestSave_LeavesNoLatestSaveBoundary_EvenWithAnOlderOneLeft()
	{
		StrongBox<int> value = new(0);
		UndoRedoService service = Service();
		service.Execute(Increment(value, "a"));
		service.MarkAsSaved("s0");
		service.Execute(Increment(value, "b"));
		service.MarkAsSaved("s1");
		service.Undo();
		service.Execute(Increment(value, "c"));

		Assert.AreEqual(1, service.SaveBoundaries.Count, "The older s0 boundary is still in the list");
		Assert.IsTrue(service.HasUnsavedChanges);
		Assert.IsNull(service.LatestSaveBoundary, "Disk holds a,b, which no position on the stack matches");
	}

	[TestMethod]
	public void TrimmingAwayTheLatestSave_LeavesNoLatestSaveBoundary()
	{
		StrongBox<int> value = new(0);
		UndoRedoService service = Service(UndoRedoOptions.Create(maxStackSize: 2));
		service.Execute(Increment(value, "a"));
		service.Execute(Increment(value, "b"));
		service.Undo();
		service.Undo();
		service.MarkAsSaved("initial");
		service.Redo();
		service.MarkAsSaved("after a");
		service.Undo();
		service.MarkAsSaved("initial again");
		service.Redo();
		service.Redo();
		service.Execute(Increment(value, "c"));

		Assert.IsTrue(service.HasUnsavedChanges);
		Assert.IsNull(service.LatestSaveBoundary);
	}

	[TestMethod]
	public void SaveBoundaryManager_GetLastSaveBoundary_IsTheLatestSave_NotTheLastListEntry()
	{
		SaveBoundaryManager manager = new();
		manager.CreateSaveBoundary(0, "s0");
		manager.CreateSaveBoundary(1, "s1");

		Assert.AreEqual("s1", manager.LatestSaveBoundary?.Description);
		Assert.AreSame(manager.LatestSaveBoundary, manager.GetLastSaveBoundary());

		// Branching away from position 1 removes the latest save and leaves the older s0 in the list
		manager.CleanupInvalidBoundaries(0);

		Assert.AreEqual(1, manager.SaveBoundaries.Count);
		Assert.IsNull(manager.LatestSaveBoundary);
		Assert.IsNull(manager.GetLastSaveBoundary());
	}

	[TestMethod]
	public void LatestSaveBoundary_SurvivesASaveAndLoad()
	{
		string register = AddToRegister.NewRegister();
		UndoRedoService service = JsonService();
		service.Execute(new AddToRegister(register, 1));
		service.MarkAsSaved("s0");
		service.Execute(new AddToRegister(register, 2));
		service.MarkAsSaved("s1");
		service.Undo();
		service.Execute(new AddToRegister(register, 3));

		byte[] saved = service.SaveStateAsync().GetAwaiter().GetResult();
		UndoRedoService reloaded = JsonService();
		Assert.IsTrue(reloaded.LoadStateAsync(saved).GetAwaiter().GetResult());

		Assert.AreEqual(1, reloaded.SaveBoundaries.Count);
		Assert.IsNull(reloaded.LatestSaveBoundary);
	}
}
