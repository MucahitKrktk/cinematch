import 'package:flutter/widgets.dart';

/// True at the accessibility text sizes (iOS "Larger Accessibility Sizes", AX1 and up: body ≥ ~1.6×).
/// Layouts that put a visual beside text switch to stacking here instead of shrinking or capping the text.
bool isAccessibilityText(BuildContext context) => MediaQuery.textScalerOf(context).scale(10) >= 16;
