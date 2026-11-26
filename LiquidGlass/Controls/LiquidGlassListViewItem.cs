using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 娑蹭綋鐜荤拑鍒楄〃椤广€傛瘡涓€椤硅嚜韬憟鐜扮嫭绔嬬殑纾ㄧ爞 + 鎶樺皠鐜荤拑鍗＄墖鏁堟灉銆?    /// BackdropVisual 浼氳嚜鍔ㄤ粠鐖剁骇 LiquidGlassListView 缁ф壙锛堜篃鍙墜鍔ㄨ缃級銆?    /// 鎵€鏈夋ā鏉夸腑鐨?Freezable 鍦?OnApplyTemplate 涓敤浠ｇ爜瀹炰緥鏇挎崲锛岄伩鍏嶅彧璇诲紓甯搞€?    /// </summary>
    public class LiquidGlassListViewItem : ListViewItem
    {
        private const double FrostMargin = 8;

        static LiquidGlassListViewItem()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassListViewItem),
                new FrameworkPropertyMetadata(typeof(LiquidGlassListViewItem)));
        }

        public LiquidGlassListViewItem()
        {
            Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                ResolveBackdrop();
                UpdateGlass();
            }), DispatcherPriority.Background);
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is bool visible && visible)
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ResolveBackdrop();
                        UpdateGlass();
                    }), DispatcherPriority.Background);
            };
            GlassUpdateHelper.HookAutoUpdate(this, () =>
            {
                ResolveBackdrop();
                UpdateGlass();
            });
        }

        #region 渚濊禆灞炴€?
        /// <summary>閲囨牱鑳屾櫙锛涙湭鎵嬪姩璁剧疆鏃惰嚜鍔ㄤ粠鐖?LiquidGlassListView 缁ф壙銆?/summary>
        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassListViewItem),
                new FrameworkPropertyMetadata(null, OnBackdropChanged));

        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var item = (LiquidGlassListViewItem)d;
            item.ApplyBackdrop();
            item.UpdateGlass();
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassListViewItem),
                new FrameworkPropertyMetadata(new CornerRadius(10)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassListViewItem),
                new FrameworkPropertyMetadata(1.5, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var item = (LiquidGlassListViewItem)d;
            if (item._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassListViewItem),
                new FrameworkPropertyMetadata(14.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        #endregion

        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;

            // 妯℃澘涓殑 Freezable 浼氳鍐荤粨涓哄彧璇伙紝鐢ㄤ唬鐮?new 鐨勬湭鍐荤粨瀹炰緥鏇挎崲
            if (_frostLayer != null)
            {
                _frostBackdrop = CreateBackdropBrush();
                _frostLayer.Background = _frostBackdrop;
                _frostClip = new RectangleGeometry();
                _frostLayer.Clip = _frostClip;
            }

            if (_glassCard != null)
            {
                _glassBackdrop = CreateBackdropBrush();
                _glassCard.Background = _glassBackdrop;
                _effect = new GlassyEffect { RefractiveIndex = 1.5f };
                _glassCard.Effect = _effect;
            }

            ResolveBackdrop();
            ApplyBackdrop();
            UpdateGlass();
        }

        /// <summary>
        /// 浠庡彲瑙嗘爲鍚戜笂鏌ユ壘鐖?LiquidGlassListView锛岀户鎵垮畠鐨?BackdropVisual銆?        /// </summary>
        private void ResolveBackdrop()
        {
            if (BackdropVisual != null)
            {
                return;
            }

            DependencyObject? parent = VisualTreeHelper.GetParent(this);
            while (parent != null)
            {
                if (parent is LiquidGlassListView list && list.BackdropVisual != null)
                {
                    BackdropVisual = list.BackdropVisual;
                    return;
                }
                parent = VisualTreeHelper.GetParent(parent);
            }
        }

        private static VisualBrush CreateBackdropBrush()
        {
            return new VisualBrush
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                ViewportUnits = BrushMappingMode.Absolute
            };
        }

        private void ApplyBackdrop()
        {
            if (_frostBackdrop != null && BackdropVisual != null)
            {
                _frostBackdrop.Visual = BackdropVisual;
            }

            if (_glassBackdrop != null && _frostLayer != null)
            {
                _glassBackdrop.Visual = _frostLayer;
            }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateGlass();
        }

        private void UpdateGlass()
        {
            if (_frostLayer == null || _glassCard == null || _tintLayer == null ||
                _frostBackdrop == null || _glassBackdrop == null || _effect == null ||
                BackdropVisual == null)
            {
                return;
            }

            var w = ActualWidth;
            var h = ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            var radius = CornerRadius.TopLeft;

            if (_frostClip != null)
            {
                _frostClip.Rect = new Rect(FrostMargin, FrostMargin, w, h);
                _frostClip.RadiusX = radius;
                _frostClip.RadiusY = radius;
            }

            _glassCard.CornerRadius = this.CornerRadius;
            _tintLayer.CornerRadius = this.CornerRadius;

            var frostW = w + FrostMargin * 2;
            var frostH = h + FrostMargin * 2;

            Point origin;
            try
            {
                origin = _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassListViewItem] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);

            _effect.CornerRadius = (float)radius;
            _effect.BezelWidth = BezelWidth;
            _effect.TextureSize = new Point(w, h);
            _effect.GlassCenter = new Point(w * 0.5, h * 0.5);
            _effect.GlassSize = new Point(w, h);
        }
    }
}

