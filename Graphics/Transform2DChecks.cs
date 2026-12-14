using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Graphics;

/// <summary>
/// Lightweight, dependency-free verification for <see cref="Transform2D"/>.
/// </summary>
/// <remarks>
/// The project has no test framework and no external test dependencies are allowed, so this class is
/// kept fully isolated: it is not referenced by the game loop. Run it from any harness, a debug hook,
/// or an interactive session by calling <see cref="RunAll"/>, which throws an
/// <see cref="InvalidOperationException"/> listing every failed check.
/// </remarks>
public static class Transform2DChecks
{
    /// <summary>Absolute tolerance used when comparing floating-point results.</summary>
    public const float Tolerance = 1e-5f;

    /// <summary>
    /// Runs every verification case and throws if any of them fail.
    /// </summary>
    /// <exception cref="InvalidOperationException">At least one check failed.</exception>
    public static void RunAll()
    {
        int passed = 0;
        var failures = new List<string>();

        void Pass(string name)
        {
            passed++;
            Console.WriteLine($"  PASS  {name}");
        }

        void Fail(string name, string detail)
        {
            failures.Add($"{name}: {detail}");
        }

        void CheckVector(string name, Vector2 actual, Vector2 expected)
        {
            if (MathF.Abs(actual.X - expected.X) > Tolerance || MathF.Abs(actual.Y - expected.Y) > Tolerance)
            {
                Fail(name, $"expected ({expected.X}, {expected.Y}) but got ({actual.X}, {actual.Y})");
                return;
            }

            Pass(name);
        }

        void CheckFloat(string name, float actual, float expected)
        {
            if (MathF.Abs(actual - expected) > Tolerance)
            {
                Fail(name, $"expected {expected} but got {actual}");
                return;
            }

            Pass(name);
        }

        void CheckTrue(string name, bool condition, string detail)
        {
            if (!condition)
            {
                Fail(name, detail);
                return;
            }

            Pass(name);
        }

        void CheckThrows(string name, Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException ex)
            {
                Pass($"{name} [{ex.GetType().Name}]");
                return;
            }
            catch (Exception ex)
            {
                Fail(name, $"expected an ArgumentException-derived exception but got {ex.GetType().Name}");
                return;
            }

            Fail(name, "expected an exception, but none was thrown");
        }

        void CheckMatrix(string name, Matrix3 actual, Matrix3 expected)
        {
            bool same =
                MathF.Abs(actual.M11 - expected.M11) <= Tolerance &&
                MathF.Abs(actual.M12 - expected.M12) <= Tolerance &&
                MathF.Abs(actual.M13 - expected.M13) <= Tolerance &&
                MathF.Abs(actual.M21 - expected.M21) <= Tolerance &&
                MathF.Abs(actual.M22 - expected.M22) <= Tolerance &&
                MathF.Abs(actual.M23 - expected.M23) <= Tolerance &&
                MathF.Abs(actual.M31 - expected.M31) <= Tolerance &&
                MathF.Abs(actual.M32 - expected.M32) <= Tolerance &&
                MathF.Abs(actual.M33 - expected.M33) <= Tolerance;

            if (!same)
            {
                Fail(name, $"expected\n{expected}\nbut got\n{actual}");
                return;
            }

            Pass(name);
        }

        Console.WriteLine("Transform2D verification:");

        // 1. Identity leaves a point unchanged.
        CheckVector(
            "1. Identity leaves a point unchanged",
            Transform2D.TransformPoint(Matrix3.Identity, new Vector2(1.5f, -2.25f)),
            new Vector2(1.5f, -2.25f));

        // 2. Translation: (1, 2) + (3, -4) = (4, -2).
        CheckVector(
            "2. Translation (1,2) by (3,-4) -> (4,-2)",
            Transform2D.TransformPoint(Transform2D.Translation(3f, -4f), new Vector2(1f, 2f)),
            new Vector2(4f, -2f));

        // 3. Translation does not affect TransformDirection.
        CheckVector(
            "3. Translation does not affect a direction",
            Transform2D.TransformDirection(Transform2D.Translation(3f, -4f), new Vector2(1f, 2f)),
            new Vector2(1f, 2f));

        // 4. Rotation by pi/2 turns (1, 0) into (0, 1) (counter-clockwise).
        CheckVector(
            "4. Rotation(pi/2) maps (1,0) -> (0,1)",
            Transform2D.TransformPoint(Transform2D.Rotation(MathF.PI / 2f), Vector2.UnitX),
            Vector2.UnitY);

        // 5. Rotation preserves vector length.
        Vector2 sample = new Vector2(3f, 4f);
        Vector2 rotated = Transform2D.TransformPoint(Transform2D.Rotation(0.7f), sample);
        CheckFloat("5. Rotation preserves length", rotated.Length, sample.Length);

        // 6. Scale (2, 3) turns (1, 2) into (2, 6).
        CheckVector(
            "6. Scale(2,3) maps (1,2) -> (2,6)",
            Transform2D.TransformPoint(Transform2D.Scale(2f, 3f), new Vector2(1f, 2f)),
            new Vector2(2f, 6f));

        // 7. ReflectionX turns (3, -5) into (3, 5).
        CheckVector(
            "7. ReflectionX maps (3,-5) -> (3,5)",
            Transform2D.TransformPoint(Transform2D.ReflectionX(), new Vector2(3f, -5f)),
            new Vector2(3f, 5f));

        // 8. ReflectionY turns (3, -5) into (-3, -5).
        CheckVector(
            "8. ReflectionY maps (3,-5) -> (-3,-5)",
            Transform2D.TransformPoint(Transform2D.ReflectionY(), new Vector2(3f, -5f)),
            new Vector2(-3f, -5f));

        // 9. Shear (2, 0) turns (0, 1) into (2, 1).
        CheckVector(
            "9. Shear(2,0) maps (0,1) -> (2,1)",
            Transform2D.TransformPoint(Transform2D.Shear(2f, 0f), new Vector2(0f, 1f)),
            new Vector2(2f, 1f));

        // 10. Composition order: left operand runs first, and reversing it changes the result.
        Matrix3 translate = Transform2D.Translation(1f, 0f);
        Matrix3 rotate = Transform2D.Rotation(MathF.PI / 2f);
        Vector2 translateThenRotate =
            Transform2D.TransformPoint(Transform2D.Compose(translate, rotate), Vector2.Zero);
        Vector2 rotateThenTranslate =
            Transform2D.TransformPoint(Transform2D.Compose(rotate, translate), Vector2.Zero);

        CheckVector(
            "10a. Compose(translate, rotate) applies translate first",
            translateThenRotate,
            new Vector2(0f, 1f));
        CheckVector(
            "10b. Compose(rotate, translate) applies rotate first",
            rotateThenTranslate,
            new Vector2(1f, 0f));
        CheckTrue(
            "10c. Reversing the order changes the result",
            (translateThenRotate - rotateThenTranslate).LengthSquared > Tolerance * Tolerance,
            "both orders produced the same point");

        // 10d. A three-step chain: scale, then rotate, then translate.
        CheckVector(
            "10d. Compose(scale, rotate, translate) applies left to right",
            Transform2D.TransformPoint(
                Transform2D.Compose(
                    Transform2D.Scale(2f, 2f),
                    Transform2D.Rotation(MathF.PI / 2f),
                    Transform2D.Translation(1f, 1f)),
                Vector2.UnitX),
            new Vector2(1f, 3f));

        // 11. Around(pivot, rotation) keeps the pivot fixed (and rotates neighbours around it).
        Vector2 pivot = new Vector2(1f, 1f);
        Matrix3 aroundPivot = Transform2D.Around(pivot, Transform2D.Rotation(MathF.PI / 2f));
        CheckVector(
            "11a. Around(pivot, rotation) keeps the pivot fixed",
            Transform2D.TransformPoint(aroundPivot, pivot),
            pivot);
        CheckVector(
            "11b. Around(pivot, rotation) rotates neighbours around the pivot",
            Transform2D.TransformPoint(aroundPivot, new Vector2(2f, 1f)),
            new Vector2(1f, 2f));

        // 12. Invalid NaN / infinity inputs are rejected.
        CheckThrows("12a. Translation(NaN, 0) rejected",
            () => Transform2D.Translation(float.NaN, 0f));
        CheckThrows("12b. Translation(0, +Infinity) rejected",
            () => Transform2D.Translation(0f, float.PositiveInfinity));
        CheckThrows("12c. Translation(vector with -Infinity) rejected",
            () => Transform2D.Translation(new Vector2(float.NegativeInfinity, 0f)));
        CheckThrows("12d. Rotation(NaN) rejected",
            () => Transform2D.Rotation(float.NaN));
        CheckThrows("12e. Scale(NaN, 1) rejected",
            () => Transform2D.Scale(float.NaN, 1f));
        CheckThrows("12f. Scale(+Infinity) rejected",
            () => Transform2D.Scale(float.PositiveInfinity));
        CheckThrows("12g. Shear(0, NaN) rejected",
            () => Transform2D.Shear(0f, float.NaN));
        CheckThrows("12h. Around(pivot with NaN) rejected",
            () => Transform2D.Around(new Vector2(float.NaN, 0f), Matrix3.Identity));
        CheckThrows("12i. TransformPoint(NaN point) rejected",
            () => Transform2D.TransformPoint(Matrix3.Identity, new Vector2(float.NaN, 0f)));
        CheckThrows("12j. TransformDirection(-Infinity direction) rejected",
            () => Transform2D.TransformDirection(Matrix3.Identity, new Vector2(0f, float.NegativeInfinity)));

        // Extra: the rotation matrix matches OpenTK's own implementation.
        const float angle = 0.73f;
        CheckMatrix(
            "13. Rotation matches OpenTK Matrix3.CreateRotationZ",
            Transform2D.Rotation(angle),
            Matrix3.CreateRotationZ(angle));

        // Extra: directions honour rotation and scale but never translation.
        CheckVector(
            "14. A direction honours rotation but not translation",
            Transform2D.TransformDirection(
                Transform2D.Compose(Transform2D.Translation(5f, 5f), Transform2D.Rotation(MathF.PI / 2f)),
                Vector2.UnitX),
            Vector2.UnitY);

        Console.WriteLine($"Transform2D: {passed} passed, {failures.Count} failed.");

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"{failures.Count} Transform2D check(s) failed:\n - " +
                string.Join("\n - ", failures));
        }
    }
}
