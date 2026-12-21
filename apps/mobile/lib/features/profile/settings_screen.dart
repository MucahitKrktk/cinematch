import 'package:flutter/material.dart';

import 'legal_screen.dart';

import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../data/api.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/page.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import '../../core/widgets/text_blocks.dart';
import '../../core/theme/app_icons.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  late final _name = TextEditingController(text: AppScope.read(context).user?.displayName ?? '');
  String? _nameError;
  bool _savingName = false;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _saveName() async {
    final n = _name.text.trim();
    setState(() => _nameError = n.length < 2 ? 'Adın en az 2 karakter olmalı.' : null);
    if (_nameError != null) return;
    setState(() => _savingName = true);
    try {
      await AppScope.read(context).updateDisplayName(n);
      if (mounted) showMessage(context, 'Adın güncellendi.');
    } catch (e) {
      if (mounted) setState(() => _nameError = errorMessage(e));
    } finally {
      if (mounted) setState(() => _savingName = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final c = context.cm;
    final user = app.user;
    return CmPage(
      title: 'Ayarlar',
      slivers: [
        SliverToBoxAdapter(
          child: Gutter(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const EditorialHeader(
                  eyebrow: 'Ayarlar',
                  title: 'Hesabın',
                  accent: 'sende.',
                  lead: 'Bilgilerini güncelle, şifreni değiştir, verilerini indir ya da hesabını kaldır.',
                ),
                const SizedBox(height: 30),
                _Section(
                  title: 'Profil',
                  children: [
                    CmTextField(
                      label: 'Görünen ad',
                      controller: _name,
                      maxLength: 60,
                      textCapitalization: TextCapitalization.words,
                      textInputAction: TextInputAction.done,
                      onSubmitted: (_) => _saveName(),
                      error: _nameError,
                      helper: 'Takip ettiğin üyeler seni bu adla görür.',
                    ),
                    const SizedBox(height: 12),
                    Align(
                      alignment: Alignment.centerLeft,
                      child: CmButton(label: 'Kaydet', size: ButtonSize.sm, busy: _savingName, onPressed: _saveName),
                    ),
                    const SizedBox(height: 16),
                    _ReadOnly(label: 'E-posta', value: user?.email ?? ''),
                  ],
                ),
                _Section(
                  title: 'Görünüm',
                  children: [
                    SegmentedControl<ThemeMode>(
                      label: 'Tema',
                      expand: true,
                      options: const [(ThemeMode.dark, 'Koyu'), (ThemeMode.light, 'Açık'), (ThemeMode.system, 'Sistem')],
                      value: app.themeMode,
                      onChanged: app.setThemeMode,
                    ),
                  ],
                ),
                _Section(
                  title: 'Güvenlik',
                  children: [
                    _Row(
                      icon: AppIcons.lock,
                      label: 'Şifreyi değiştir',
                      detail: 'Diğer cihazlardaki oturumlar kapanır.',
                      onTap: () => _changePassword(context),
                    ),
                  ],
                ),
                _Section(
                  title: 'Topluluk',
                  children: [
                    _Row(icon: AppIcons.noPerson, label: 'Engellenen üyeler', onTap: () => context.push('/profile/settings/blocked')),
                  ],
                ),
                _Section(
                  title: 'Verilerin',
                  children: [
                    _Row(
                      icon: AppIcons.download,
                      label: 'Verilerimi indir',
                      detail: 'Hesabın, kütüphanen, listelerin ve takiplerin (JSON).',
                      onTap: () => _export(context),
                    ),
                  ],
                ),
                if (app.api.isSample)
                  _Section(
                    title: 'Prototip',
                    children: [
                      Text(
                        'Bu uygulama şimdilik örnek veriyle çalışır. Beğenilerin, listelerin ve yorumların yalnızca bu cihazda, uygulama açıkken tutulur; sunucuya gönderilmez.',
                        style: CmType.body(c.fgMuted, size: 14),
                      ),
                      const SizedBox(height: 8),
                      MergeSemantics(
                        child: Row(
                          children: [
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text('Çevrimdışı gibi davran', style: CmType.label(c.fg, size: 15)),
                                  Text('Bağlantı yokken ekranların nasıl göründüğünü dene.', style: CmType.meta(c.fgMuted)),
                                ],
                              ),
                            ),
                            Switch.adaptive(value: app.offlineSimulated, activeTrackColor: Cm.cream, onChanged: app.setOfflineSimulated),
                          ],
                        ),
                      ),
                    ],
                  ),
                _Section(
                  title: 'Hukuki',
                  children: [
                    _Row(icon: AppIcons.privacy, label: 'Gizlilik Politikası', onTap: () => context.push('/privacy')),
                    _Row(icon: AppIcons.document, label: 'Kullanım Koşulları', onTap: () => context.push('/terms')),
                  ],
                ),
                const _Section(title: 'Veri kaynağı', children: [TmdbCredit()]),
                CmButton(
                  label: 'Çıkış yap',
                  icon: AppIcons.logout,
                  variant: ButtonVariant.outline,
                  expand: true,
                  onPressed: () async {
                    if (await confirm(
                      context,
                      title: 'Çıkış yapılsın mı?',
                      body: app.api.isSample
                          ? 'Bu cihazdaki örnek verilerin silinir.'
                          : 'Bu cihazdaki oturumun kapanır; verilerin hesabında kalır.',
                      action: 'Çıkış yap',
                    )) {
                      app.signOut();
                    }
                  },
                ),
                const SizedBox(height: 36),
                Container(
                  padding: const EdgeInsets.all(16),
                  decoration: BoxDecoration(
                    borderRadius: BorderRadius.circular(Radii.card),
                    border: Border.all(color: Cm.alert.withValues(alpha: 0.35)),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text('Hesabı sil', style: CmType.label(c.fg, size: 15.5, weight: FontWeight.w600)),
                      const SizedBox(height: 4),
                      Text(
                        'Hesabın ve ona bağlı tüm veriler kalıcı olarak silinir. Bu işlem geri alınamaz.',
                        style: CmType.body(c.fgMuted, size: 14),
                      ),
                      const SizedBox(height: 12),
                      CmButton(
                        label: 'Hesabımı kalıcı olarak sil',
                        variant: ButtonVariant.outline,
                        tint: Cm.alert,
                        onPressed: () => _delete(context),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Future<void> _changePassword(BuildContext context) => showCmSheet(
    context,
    title: 'Şifreyi değiştir',
    builder: (_) => _PasswordForm(host: context),
  );

  Future<void> _export(BuildContext context) async {
    final app = AppScope.read(context);
    try {
      final json = await app.api.exportData();
      if (!context.mounted) return;
      await showCmSheet(
        context,
        title: 'Verilerin',
        subtitle: 'Verilerin aşağıda; seçip kopyalayabilirsin.',
        builder: (sheet) => Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Container(
              constraints: const BoxConstraints(maxHeight: 280),
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: sheet.cm.surface,
                borderRadius: BorderRadius.circular(Radii.control),
                border: Border.all(color: sheet.cm.line),
              ),
              child: SingleChildScrollView(
                child: SelectableText(
                  json,
                  style: TextStyle(fontFamily: 'Menlo', fontSize: 11.5, color: sheet.cm.fgMuted, height: 1.4),
                ),
              ),
            ),
            const SizedBox(height: 14),
            CmButton(
              label: 'Panoya kopyala',
              icon: AppIcons.copy,
              onPressed: () async {
                await Clipboard.setData(ClipboardData(text: json));
                if (sheet.mounted) Navigator.pop(sheet);
                if (context.mounted) showMessage(context, 'Verilerin panoya kopyalandı.');
              },
            ),
          ],
        ),
      );
    } catch (e) {
      if (context.mounted) showError(context, e);
    }
  }

  Future<void> _delete(BuildContext context) => showCmSheet(
    context,
    title: 'Hesabı sil',
    subtitle: 'Devam etmek için şifreni yaz. Bu işlem geri alınamaz.',
    builder: (_) => const _DeleteForm(),
  );
}

class _Section extends StatelessWidget {
  const _Section({required this.title, required this.children});
  final String title;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 34),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(header: true, child: Text(title, style: CmType.section(context.cm.fg))),
        const SizedBox(height: 14),
        ...children,
      ],
    ),
  );
}

class _ReadOnly extends StatelessWidget {
  const _ReadOnly({required this.label, required this.value});
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return MergeSemantics(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(label, style: CmType.label(c.fgMuted, size: 13)),
          const SizedBox(height: 4),
          Text(value, style: CmType.body(c.fg, size: 15.5)),
        ],
      ),
    );
  }
}

class _Row extends StatelessWidget {
  const _Row({required this.icon, required this.label, required this.onTap, this.detail});
  final IconData icon;
  final String label;
  final String? detail;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: [label, ?detail].join('. '),
      excludeChildSemantics: true,
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: 14),
        decoration: BoxDecoration(
          border: Border(bottom: BorderSide(color: c.line)),
        ),
        child: Row(
          children: [
            Icon(icon, size: 19, color: c.fg),
            const SizedBox(width: 14),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(label, style: CmType.label(c.fg, size: 15.5)),
                  if (detail != null) Text(detail!, style: CmType.meta(c.fgMuted)),
                ],
              ),
            ),
            Icon(AppIcons.disclosure, size: 18, color: c.fgSubtle),
          ],
        ),
      ),
    );
  }
}

class _PasswordForm extends StatefulWidget {
  const _PasswordForm({required this.host});
  final BuildContext host;

  @override
  State<_PasswordForm> createState() => _PasswordFormState();
}

class _PasswordFormState extends State<_PasswordForm> {
  final _current = TextEditingController();
  final _next = TextEditingController();
  final _repeat = TextEditingController();
  String? _currentError, _nextError, _repeatError;
  bool _busy = false;

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    _repeat.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _currentError = _current.text.isEmpty ? 'Mevcut şifreni yaz.' : null;
      _nextError = validateNewPassword(_next.text);
      _repeatError = _repeat.text != _next.text ? 'Şifreler aynı değil.' : null;
    });
    if (_currentError != null || _nextError != null || _repeatError != null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).api.changePassword(_current.text, _next.text);
      if (!mounted) return;
      Navigator.pop(context);
      if (widget.host.mounted) showMessage(widget.host, 'Şifren değiştirildi. Diğer cihazlardaki oturumlar kapatıldı.');
    } catch (e) {
      setState(() {
        _busy = false;
        // A rule about the new password belongs under it; everything else (wrong current password, connection) above.
        if (e is ApiException && e.field == 'newPassword') {
          _nextError = errorMessage(e);
        } else {
          _currentError = errorMessage(e);
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) => AutofillGroup(
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        CmTextField(
          label: 'Mevcut şifre',
          controller: _current,
          obscure: true,
          autofillHints: const [AutofillHints.password],
          textInputAction: TextInputAction.next,
          error: _currentError,
          autofocus: true,
        ),
        const SizedBox(height: 14),
        CmTextField(
          label: 'Yeni şifre',
          controller: _next,
          obscure: true,
          autofillHints: const [AutofillHints.newPassword],
          textInputAction: TextInputAction.next,
          error: _nextError,
          helper: 'En az 8 karakter; harf ve rakam birlikte.',
        ),
        const SizedBox(height: 14),
        CmTextField(
          label: 'Yeni şifre (tekrar)',
          controller: _repeat,
          obscure: true,
          textInputAction: TextInputAction.done,
          onSubmitted: (_) => _submit(),
          error: _repeatError,
        ),
        const SizedBox(height: 20),
        CmButton(label: 'Şifreyi değiştir', busy: _busy, onPressed: _submit),
      ],
    ),
  );
}

class _DeleteForm extends StatefulWidget {
  const _DeleteForm();

  @override
  State<_DeleteForm> createState() => _DeleteFormState();
}

class _DeleteFormState extends State<_DeleteForm> {
  final _password = TextEditingController();
  String? _error;
  bool _busy = false;

  @override
  void dispose() {
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_password.text.isEmpty) {
      setState(() => _error = 'Şifreni yaz.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final app = AppScope.read(context);
      Navigator.pop(context);
      await app.deleteAccount(_password.text);
    } catch (e) {
      if (mounted) {
        setState(() {
          _busy = false;
          _error = errorMessage(e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      CmTextField(
        label: 'Şifre',
        controller: _password,
        obscure: true,
        autofocus: true,
        textInputAction: TextInputAction.done,
        onSubmitted: (_) => _submit(),
        error: _error,
      ),
      const SizedBox(height: 20),
      CmButton(label: 'Hesabımı kalıcı olarak sil', variant: ButtonVariant.outline, tint: Cm.alert, busy: _busy, onPressed: _submit),
    ],
  );
}
