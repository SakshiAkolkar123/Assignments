using System;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;

namespace CreateWall
{
    [Transaction(TransactionMode.Manual)]
    public class CreateWallCmd : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIDocument uidoc = commandData.Application.ActiveUIDocument;
            Document doc = uidoc.Document;

            try
            {
                // 1) Get a Level to host the wall (e.g., Level 1)
                Level level = new FilteredElementCollector(doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .FirstOrDefault(l => l.Name.Equals("Level 1", StringComparison.OrdinalIgnoreCase));

                if (level == null)
                {
                    message = "Level 'Level 1' not found.";
                    return Result.Failed;
                }

                // 2) Define wall baseline (in Revit internal units: feet)
                XYZ p0 = new XYZ(0, 0, 0);
                XYZ p1 = new XYZ(30, 0, 0); // 30 feet long wall
                Line baseline = Line.CreateBound(p0, p1);

                // 3) (Optional) Pick a specific WallType
                WallType wallType = new FilteredElementCollector(doc)
                    .OfClass(typeof(WallType))
                    .Cast<WallType>()
                    .FirstOrDefault(wt => wt.Kind == WallKind.Basic && wt.Name.Contains("Generic - 200mm"));

                using (Transaction tx = new Transaction(doc, "Create wall"))
                {
                    tx.Start();

                    Wall wall;

                    if (wallType == null)
                    {
                        // Overload: Create with level only, default type
                        wall = Wall.Create(doc, baseline, level.Id, false);

                        // Set unconnected height if not top-constrained
                        Parameter topConstr = wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE);
                        if (topConstr != null && topConstr.AsElementId() == ElementId.InvalidElementId)
                        {
                            Parameter unconn = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                            if (unconn != null && !unconn.IsReadOnly)
                            {
                                double h = UnitUtils.ConvertToInternalUnits(3000, UnitTypeId.Millimeters);
                                unconn.Set(h);
                            }
                        }
                    }
                    else
                    {
                        // Overload: Create with explicit type + height
                        double unconnHeight = UnitUtils.ConvertToInternalUnits(3000, UnitTypeId.Millimeters); // 3000 mm
                        double baseOffset = 0.0;
                        bool flip = false;
                        bool structural = false;

                        wall = Wall.Create(doc, baseline, wallType.Id, level.Id,
                                           unconnHeight, baseOffset, flip, structural);
                    }

                    tx.Commit();
                }

                TaskDialog.Show("Create Wall", "Wall created successfully.");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}