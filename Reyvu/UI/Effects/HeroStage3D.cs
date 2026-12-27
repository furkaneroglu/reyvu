using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace Reyvu.UI;

/// <summary>
/// Hardware-accelerated native WPF Viewport3D floating poster showcase stage.
/// Uses PerspectiveCamera, AmbientLight, pointer-tracked DirectionalLight, and
/// Diffuse + SpecularMaterial on a rounded 2:3 poster texture.
/// Falls back cleanly to a sleek 2D card when 3D is disabled, ReducedMotion is active,
/// or the machine runs software rendering (RenderCapability.Tier == 0).
/// </summary>
public sealed class HeroStage3D : Grid
{
    public static bool Effects3DEnabled { get; set; } = true;
    public static bool Hardware3DAvailable => (RenderCapability.Tier >> 16) > 0;

    readonly double restYaw;
    readonly double restPitch;
    readonly AxisAngleRotation3D? rotX;
    readonly AxisAngleRotation3D? rotY;
    readonly DirectionalLight? keyLight;
    readonly Border ambientGlow;
    readonly Border posterHost2D;
    readonly Grid posterVisualHost;
    readonly FrameworkElement? viewport3D;
    readonly bool using3D;

    public HeroStage3D(double width = 186, double height = 278, double restYawDeg = -7.0, double restPitchDeg = 2.0)
    {
        Width = width + 44;
        Height = height + 36;
        restYaw = restYawDeg;
        restPitch = restPitchDeg;
        ClipToBounds = false;
        IsHitTestVisible = false;

        // Soft backlight halo colored from artwork dominant color
        ambientGlow = new Border
        {
            Width = width + 50,
            Height = height + 30,
            CornerRadius = new CornerRadius(32),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.62,
            IsHitTestVisible = false
        };
        SetAmbientColor(Color.FromRgb(189, 245, 116));
        Children.Add(ambientGlow);

        posterVisualHost = new Grid { Width = width, Height = height };
        posterHost2D = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(14),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Background = Theme.Paint("#121622"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = posterVisualHost
        };
        ApplyRoundedClip(posterVisualHost, 13);

        using3D = Effects3DEnabled && !Motion.ReducedMotion && Hardware3DAvailable;

        if (using3D)
        {
            // Keep posterHost2D as a live visual source inside a tiny invisible host so VisualBrush renders crisply
            posterHost2D.Effect = null;

            double aspect = height / width;
            var mesh = new MeshGeometry3D
            {
                Positions =
                [
                    new(-1, -aspect, 0),
                    new(1, -aspect, 0),
                    new(1, aspect, 0),
                    new(-1, aspect, 0)
                ],
                TextureCoordinates =
                [
                    new(0, 1),
                    new(1, 1),
                    new(1, 0),
                    new(0, 0)
                ],
                Normals =
                [
                    new(0, 0, 1),
                    new(0, 0, 1),
                    new(0, 0, 1),
                    new(0, 0, 1)
                ],
                TriangleIndices = [0, 1, 2, 0, 2, 3]
            };
            mesh.Freeze();

            var visualBrush = new VisualBrush(posterHost2D)
            {
                Stretch = Stretch.Fill
            };
            RenderOptions.SetCachingHint(visualBrush, CachingHint.Cache);

            var matGroup = new MaterialGroup();
            matGroup.Children.Add(new DiffuseMaterial(visualBrush));
            matGroup.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(88, 255, 255, 255)), 42));

            var backMat = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(18, 22, 34)));
            backMat.Freeze();

            var model = new GeometryModel3D(mesh, matGroup)
            {
                BackMaterial = backMat
            };

            rotX = new AxisAngleRotation3D(new Vector3D(1, 0, 0), restPitch);
            rotY = new AxisAngleRotation3D(new Vector3D(0, 1, 0), restYaw);
            var tGroup = new Transform3DGroup();
            tGroup.Children.Add(new RotateTransform3D(rotX));
            tGroup.Children.Add(new RotateTransform3D(rotY));
            model.Transform = tGroup;

            keyLight = new DirectionalLight(Color.FromRgb(255, 252, 245), new Vector3D(-0.4, -0.35, -1.0));
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(212, 216, 224)));
            lights.Children.Add(keyLight);

            var vp = new Viewport3D
            {
                Width = width + 44,
                Height = height + 36,
                ClipToBounds = false,
                IsHitTestVisible = false,
                Camera = new PerspectiveCamera(new Point3D(0, 0, 4.9), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 38),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 32,
                    ShadowDepth = 10,
                    Direction = 270,
                    Opacity = 0.58,
                    Color = Colors.Black
                }
            };
            vp.Children.Add(new ModelVisual3D { Content = lights });
            vp.Children.Add(new ModelVisual3D { Content = model });

            viewport3D = vp;
            Children.Add(vp);
        }
        else
        {
            posterHost2D.Effect = new DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 10,
                Direction = 270,
                Opacity = 0.52,
                Color = Colors.Black
            };
            Children.Add(posterHost2D);
        }
    }

    public void SetPosterContent(UIElement content)
    {
        posterVisualHost.Children.Clear();
        posterVisualHost.Children.Add(content);
    }

    public void SetAmbientColor(Color color)
    {
        var brush = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(128, color.R, color.G, color.B), 0.0),
                new(Color.FromArgb(40, color.R, color.G, color.B), 0.58),
                new(Color.FromArgb(0, color.R, color.G, color.B), 1.0)
            })
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.65,
            RadiusY = 0.65
        };
        brush.Freeze();
        ambientGlow.Background = brush;
    }

    public void UpdatePointer(double normX, double normY)
    {
        if (!using3D || rotX == null || rotY == null || keyLight == null) return;
        normX = Math.Clamp(normX, -1.0, 1.0);
        normY = Math.Clamp(normY, -1.0, 1.0);

        rotY.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        rotX.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        rotY.Angle = restYaw + normX * 8.5;
        rotX.Angle = restPitch + normY * 5.0;
        keyLight.Direction = new Vector3D(-0.4 + normX * 0.55, -0.35 + normY * 0.45, -1.0);
    }

    public void ResetPointer()
    {
        if (!using3D || rotX == null || rotY == null || keyLight == null) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        rotY.BeginAnimation(AxisAngleRotation3D.AngleProperty,
            new DoubleAnimation(restYaw, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        rotX.BeginAnimation(AxisAngleRotation3D.AngleProperty,
            new DoubleAnimation(restPitch, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        keyLight.Direction = new Vector3D(-0.4, -0.35, -1.0);
    }

    public void AttachTrackingSurface(FrameworkElement surface)
    {
        if (!using3D) return;
        surface.MouseMove += (_, e) =>
        {
            if (Motion.ReducedMotion || !Effects3DEnabled || surface.ActualWidth <= 0 || surface.ActualHeight <= 0)
                return;
            var pos = e.GetPosition(surface);
            double nx = (pos.X / surface.ActualWidth) * 2.0 - 1.0;
            double ny = (pos.Y / surface.ActualHeight) * 2.0 - 1.0;
            UpdatePointer(nx, ny);
        };
        surface.MouseLeave += (_, _) => ResetPointer();
    }

    static void ApplyRoundedClip(FrameworkElement target, double radius)
    {
        void Update()
        {
            if (target.ActualWidth > 0 && target.ActualHeight > 0)
            {
                var g = new RectangleGeometry(new Rect(0, 0, target.ActualWidth, target.ActualHeight), radius, radius);
                g.Freeze();
                target.Clip = g;
            }
        }
        target.SizeChanged += (_, _) => Update();
        target.Loaded += (_, _) => Update();
    }
}
