import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../theme/tokens.dart';
import '../theme/typography.dart';
import 'pressable.dart';
import '../theme/app_icons.dart';

/// Web `TextField`: label above (13px muted), 48px rounded control, error below. Validation is up to the caller.
class CmTextField extends StatefulWidget {
  const CmTextField({
    super.key,
    required this.label,
    this.controller,
    this.hint,
    this.error,
    this.helper,
    this.keyboardType,
    this.textInputAction,
    this.obscure = false,
    this.autofillHints,
    this.onSubmitted,
    this.onChanged,
    this.maxLength,
    this.maxLines = 1,
    this.minLines,
    this.autofocus = false,
    this.focusNode,
    this.textCapitalization = TextCapitalization.none,
    this.prefixIcon,
  });

  final String label;
  final TextEditingController? controller;
  final String? hint;
  final String? error;
  final String? helper;
  final TextInputType? keyboardType;
  final TextInputAction? textInputAction;
  final bool obscure;
  final Iterable<String>? autofillHints;
  final ValueChanged<String>? onSubmitted;
  final ValueChanged<String>? onChanged;
  final int? maxLength;
  final int maxLines;
  final int? minLines;
  final bool autofocus;
  final FocusNode? focusNode;
  final TextCapitalization textCapitalization;
  final IconData? prefixIcon;

  @override
  State<CmTextField> createState() => _CmTextFieldState();
}

class _CmTextFieldState extends State<CmTextField> {
  bool _hidden = true;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    final hasError = widget.error != null;
    final border = OutlineInputBorder(
      borderRadius: BorderRadius.circular(Radii.control),
      borderSide: BorderSide(color: hasError ? Cm.alert.withValues(alpha: 0.8) : c.lineStrong),
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(widget.label, style: CmType.label(c.fgMuted, size: 13)),
        const SizedBox(height: 7),
        TextField(
          controller: widget.controller,
          focusNode: widget.focusNode,
          autofocus: widget.autofocus,
          keyboardType: widget.keyboardType,
          textInputAction: widget.textInputAction,
          obscureText: widget.obscure && _hidden,
          autocorrect: !widget.obscure && widget.keyboardType != TextInputType.emailAddress,
          enableSuggestions: !widget.obscure,
          autofillHints: widget.autofillHints,
          onSubmitted: widget.onSubmitted,
          onChanged: widget.onChanged,
          maxLines: widget.obscure ? 1 : widget.maxLines,
          minLines: widget.minLines,
          textCapitalization: widget.textCapitalization,
          inputFormatters: [if (widget.maxLength != null) LengthLimitingTextInputFormatter(widget.maxLength)],
          style: CmType.body(c.fg, size: 16, height: 1.35),
          cursorColor: c.fg,
          decoration: InputDecoration(
            isDense: true,
            hintText: widget.hint,
            hintStyle: CmType.body(c.fgSubtle, size: 16, height: 1.35),
            filled: true,
            fillColor: c.surface.withValues(alpha: c.isDark ? 0.7 : 1),
            contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
            enabledBorder: border,
            border: border,
            focusedBorder: border.copyWith(borderSide: BorderSide(color: hasError ? Cm.alert : c.fg.withValues(alpha: 0.6), width: 1.4)),
            prefixIcon: widget.prefixIcon == null ? null : Icon(widget.prefixIcon, size: 18, color: c.fgMuted),
            suffixIcon: widget.obscure
                ? Pressable(
                    onTap: () => setState(() => _hidden = !_hidden),
                    semanticLabel: _hidden ? 'Şifreyi göster' : 'Şifreyi gizle',
                    excludeChildSemantics: true,
                    child: SizedBox.square(
                      dimension: 44,
                      child: Icon(_hidden ? AppIcons.watched : AppIcons.hidden, size: 18, color: c.fgMuted),
                    ),
                  )
                : null,
            errorText: null,
          ),
        ),
        if (hasError || widget.helper != null) ...[
          const SizedBox(height: 6),
          Semantics(
            liveRegion: hasError,
            child: Text(widget.error ?? widget.helper!, style: CmType.meta(hasError ? const Color(0xFFF08A8D) : c.fgSubtle, size: 12.5)),
          ),
        ],
      ],
    );
  }
}

/// Form-level notice (web `FormAlert`).
class FormAlert extends StatelessWidget {
  const FormAlert(this.message, {super.key, this.success = false});
  final String message;
  final bool success;

  @override
  Widget build(BuildContext context) {
    final color = success ? Cm.like : Cm.alert;
    return Semantics(
      liveRegion: true,
      child: Container(
        width: double.infinity,
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: color.withValues(alpha: 0.1),
          borderRadius: BorderRadius.circular(Radii.control),
          border: Border.all(color: color.withValues(alpha: 0.4)),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(success ? AppIcons.success : AppIcons.alert, size: 18, color: color),
            const SizedBox(width: 10),
            Expanded(child: Text(message, style: CmType.body(context.cm.fg, size: 14))),
          ],
        ),
      ),
    );
  }
}

final emailPattern = RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$');

String? validateEmail(String v) {
  if (v.trim().isEmpty) return 'E-posta adresini yaz.';
  if (!emailPattern.hasMatch(v.trim())) return 'Geçerli bir e-posta adresi yaz.';
  return null;
}

String? validateNewPassword(String v) {
  if (v.length < 8) return 'Şifre en az 8 karakter olmalı.';
  if (!RegExp(r'[A-Za-zÇĞİÖŞÜçğıöşü]').hasMatch(v) || !RegExp(r'\d').hasMatch(v)) return 'Harf ve rakam birlikte kullan.';
  return null;
}
