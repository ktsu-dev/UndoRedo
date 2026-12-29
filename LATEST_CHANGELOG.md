## v3.6.0 (minor)

Changes since v3.5.0:

- Round-trip the latest save point in the documented custom serializers [patch] (Claude)
- Expose the save that matches disk as LatestSaveBoundary [minor] (Claude)
- Raise a boundary walk's step events once the walk has stopped [patch] (Claude)
- Round-trip save points under IgnoreReadOnlyProperties and ReferenceHandler.Preserve [patch] (Claude)
- Compare reloaded CustomData values boxed instead of with == (Claude)
- Load a whole-valued double in CustomData back as a double [patch] (Claude)
- Apply a mergeable edit on its own when the merge itself throws [patch] (Claude)

