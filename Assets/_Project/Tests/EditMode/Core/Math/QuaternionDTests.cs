using NUnit.Framework;
using Spatium.Core.Math;

namespace Spatium.Tests.EditMode.Core.Math
{
    public sealed class QuaternionDTests
    {
        const double Tolerance = 1e-12;

        static void AssertClose(Vector3d expected, Vector3d actual)
        {
            Assert.That(Vector3d.Distance(expected, actual), Is.LessThan(Tolerance), $"expected {expected}, got {actual}");
        }

        [Test]
        public void AxisAngle_is_right_handed()
        {
            // +90° about Z takes X to Y in a right-handed frame.
            AssertClose(Vector3d.UnitY, QuaternionD.AxisAngle(Vector3d.UnitZ, System.Math.PI / 2).Rotate(Vector3d.UnitX));
        }

        [Test]
        public void Product_applies_the_right_operand_first()
        {
            QuaternionD aboutZ = QuaternionD.AxisAngle(Vector3d.UnitZ, System.Math.PI / 2);
            QuaternionD aboutX = QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI / 2);
            // X --aboutZ--> Y --aboutX--> Z
            AssertClose(Vector3d.UnitZ, (aboutX * aboutZ).Rotate(Vector3d.UnitX));
        }

        [Test]
        public void Inverse_undoes_the_rotation()
        {
            QuaternionD q = QuaternionD.AxisAngle(new Vector3d(1, 2, 3), 1.234);
            var v = new Vector3d(-4, 5, 0.5);
            AssertClose(v, q.Inverse.Rotate(q.Rotate(v)));
        }

        [Test]
        public void LookRotation_and_FromBasis_put_the_axes_where_asked()
        {
            var forward = new Vector3d(1, 1, 0);
            QuaternionD q = QuaternionD.LookRotation(forward, Vector3d.UnitZ);
            AssertClose(forward.Normalized, q.Rotate(Vector3d.UnitZ));
            AssertClose(Vector3d.UnitZ, q.Rotate(Vector3d.UnitY));
            // right-handed: local X = up × forward
            AssertClose(Vector3d.Cross(Vector3d.UnitZ, forward).Normalized, q.Rotate(Vector3d.UnitX));
        }

        [Test]
        public void FromTo_handles_opposite_directions()
        {
            QuaternionD q = QuaternionD.FromTo(Vector3d.UnitX, -Vector3d.UnitX);
            AssertClose(-Vector3d.UnitX, q.Rotate(Vector3d.UnitX));
        }

        [Test]
        public void Rotation_vector_round_trips()
        {
            var rv = new Vector3d(0.3, -1.1, 0.7);
            AssertClose(rv, QuaternionD.FromRotationVector(rv).ToRotationVector());
        }

        [Test]
        public void Slerp_halfway_is_half_the_angle()
        {
            QuaternionD q = QuaternionD.Slerp(QuaternionD.Identity, QuaternionD.AxisAngle(Vector3d.UnitZ, 1.0), 0.5);
            AssertClose(QuaternionD.AxisAngle(Vector3d.UnitZ, 0.5).Rotate(Vector3d.UnitX), q.Rotate(Vector3d.UnitX));
        }
    }
}
