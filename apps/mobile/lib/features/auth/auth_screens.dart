import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';

import '../../app/app_state.dart';
import '../../core/theme/tokens.dart';
import '../../core/theme/typography.dart';
import '../../core/widgets/buttons.dart';
import '../../core/widgets/forms.dart';
import '../../core/widgets/pressable.dart';
import '../../core/widgets/states.dart';
import 'auth_layout.dart';
import '../../core/theme/app_icons.dart';

class _TextLink extends StatelessWidget {
  const _TextLink({required this.lead, required this.action, required this.onTap});
  final String lead;
  final String action;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return Pressable(
      onTap: onTap,
      semanticLabel: '$lead $action',
      excludeChildSemantics: true,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 12),
        child: Text.rich(
          TextSpan(
            text: '$lead ',
            children: [
              TextSpan(
                text: action,
                style: CmType.label(c.fg, size: 14.5, weight: FontWeight.w600).copyWith(decoration: TextDecoration.underline),
              ),
            ],
          ),
          style: CmType.body(c.fgMuted, size: 14.5),
          textAlign: TextAlign.center,
        ),
      ),
    );
  }
}

// ---- Giriş -------------------------------------------------------------------------------------------------------

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  String? _emailError, _passwordError, _formError;
  bool _busy = false;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _emailError = validateEmail(_email.text);
      _passwordError = _password.text.isEmpty ? 'Şifreni yaz.' : null;
      _formError = null;
    });
    if (_emailError != null || _passwordError != null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).login(_email.text.trim(), _password.text);
      TextInput.finishAutofillContext();
    } catch (e) {
      if (mounted) setState(() => _formError = errorMessage(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => AuthLayout(
    eyebrow: 'Giriş yap',
    title: 'Tekrar',
    accent: 'hoş geldin.',
    backdropIndex: 1,
    children: [
      if (_formError != null) ...[FormAlert(_formError!), const SizedBox(height: 18)],
      CmTextField(
        label: 'E-posta',
        controller: _email,
        keyboardType: TextInputType.emailAddress,
        textInputAction: TextInputAction.next,
        autofillHints: const [AutofillHints.email],
        error: _emailError,
        hint: 'ornek@eposta.com',
      ),
      const SizedBox(height: 16),
      CmTextField(
        label: 'Şifre',
        controller: _password,
        obscure: true,
        textInputAction: TextInputAction.done,
        autofillHints: const [AutofillHints.password],
        onSubmitted: (_) => _submit(),
        error: _passwordError,
      ),
      Align(
        alignment: Alignment.centerRight,
        child: Pressable(
          onTap: () => context.push('/forgot-password'),
          semanticLabel: 'Şifremi unuttum',
          excludeChildSemantics: true,
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 12),
            child: Text('Şifremi unuttum', style: CmType.label(context.cm.fgMuted, size: 14)),
          ),
        ),
      ),
      const SizedBox(height: 8),
      CmButton(label: 'Giriş yap', expand: true, size: ButtonSize.lg, busy: _busy, onPressed: _submit),
      const SizedBox(height: 6),
      _TextLink(lead: 'Hesabın yok mu?', action: 'Kayıt ol', onTap: () => context.pushReplacement('/register')),
    ],
  );
}

// ---- Kayıt -------------------------------------------------------------------------------------------------------

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key});

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();
  String? _nameError, _emailError, _passwordError, _formError;
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _nameError = _name.text.trim().length < 2 ? 'Adını yaz (en az 2 karakter).' : null;
      _emailError = validateEmail(_email.text);
      _passwordError = validateNewPassword(_password.text);
      _formError = null;
    });
    if (_nameError != null || _emailError != null || _passwordError != null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).register(_email.text.trim(), _name.text.trim(), _password.text);
      TextInput.finishAutofillContext();
    } catch (e) {
      if (mounted) setState(() => _formError = errorMessage(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    return AuthLayout(
      eyebrow: 'Hesap oluştur',
      title: 'Aramıza',
      accent: 'katıl.',
      lead: 'Birkaç dakikada zevkini tanıyalım; öneriler ilk günden sana göre olsun.',
      backdropIndex: 2,
      children: [
        if (_formError != null) ...[FormAlert(_formError!), const SizedBox(height: 18)],
        CmTextField(
          label: 'Adın',
          controller: _name,
          textInputAction: TextInputAction.next,
          textCapitalization: TextCapitalization.words,
          autofillHints: const [AutofillHints.name],
          maxLength: 60,
          error: _nameError,
          helper: 'Takip ettiğin üyeler seni bu adla görür.',
        ),
        const SizedBox(height: 16),
        CmTextField(
          label: 'E-posta',
          controller: _email,
          keyboardType: TextInputType.emailAddress,
          textInputAction: TextInputAction.next,
          autofillHints: const [AutofillHints.email],
          error: _emailError,
        ),
        const SizedBox(height: 16),
        CmTextField(
          label: 'Şifre',
          controller: _password,
          obscure: true,
          textInputAction: TextInputAction.done,
          autofillHints: const [AutofillHints.newPassword],
          onSubmitted: (_) => _submit(),
          error: _passwordError,
          helper: 'En az 8 karakter; harf ve rakam birlikte.',
        ),
        const SizedBox(height: 22),
        CmButton(label: 'Hesap oluştur', expand: true, size: ButtonSize.lg, busy: _busy, onPressed: _submit),
        const SizedBox(height: 14),
        Wrap(
          alignment: WrapAlignment.center,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            Text('Hesap oluşturarak ', style: CmType.meta(c.fgMuted)),
            _InlineLink('Kullanım Koşulları', () => context.push('/terms')),
            Text('’nı kabul edersin. ', style: CmType.meta(c.fgMuted)),
            Text('Verilerini nasıl işliyoruz: ', style: CmType.meta(c.fgMuted)),
            _InlineLink('Gizlilik Politikası', () => context.push('/privacy')),
          ],
        ),
        _TextLink(lead: 'Zaten hesabın var mı?', action: 'Giriş yap', onTap: () => context.pushReplacement('/login')),
      ],
    );
  }
}

class _InlineLink extends StatelessWidget {
  const _InlineLink(this.label, this.onTap);
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Pressable(
    onTap: onTap,
    semanticLabel: label,
    excludeChildSemantics: true,
    child: Padding(
      padding: const EdgeInsets.symmetric(vertical: 10),
      child: Text(label, style: CmType.meta(context.cm.fg).copyWith(decoration: TextDecoration.underline)),
    ),
  );
}

// ---- Şifremi unuttum ---------------------------------------------------------------------------------------------

class ForgotPasswordScreen extends StatefulWidget {
  const ForgotPasswordScreen({super.key});

  @override
  State<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends State<ForgotPasswordScreen> {
  final _email = TextEditingController();
  String? _error, _formError;
  bool _busy = false, _sent = false;

  @override
  void dispose() {
    _email.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _error = validateEmail(_email.text);
      _formError = null;
    });
    if (_error != null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).api.forgotPassword(_email.text.trim());
      if (mounted) setState(() => _sent = true);
    } catch (e) {
      if (mounted) setState(() => _formError = errorMessage(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.cm;
    if (_sent) {
      return AuthLayout(
        eyebrow: 'Şifremi unuttum',
        title: 'E-postanı',
        accent: 'kontrol et.',
        backdropIndex: 3,
        children: [
          // The same message whether or not the address has an account: nobody can probe who is a member.
          FormAlert(
            '${_email.text.trim()} adresine kayıtlı bir hesap varsa, şifre sıfırlama bağlantısı birkaç dakika içinde gelecek. Bağlantı 60 dakika geçerlidir.',
            success: true,
          ),
          const SizedBox(height: 20),
          if (AppScope.of(context).api.isSample) ...[
            Text('Prototipte e-posta gönderilmez. Bağlantının açacağı ekranı görmek için:', style: CmType.body(c.fgMuted, size: 14)),
            const SizedBox(height: 12),
            CmButton(
              label: 'Sıfırlama ekranını aç (örnek)',
              icon: AppIcons.forward,
              variant: ButtonVariant.outline,
              expand: true,
              onPressed: () => context.push('/reset-password?token=ornek-baglanti'),
            ),
          ] else ...[
            // The e-mailed link points at the CineMatch web site; the app does not handle that link (no universal or
            // app links are set up), so the reset is finished in the browser.
            Text('Şifreni yenilemek için:', style: CmType.label(c.fg, size: 15, weight: FontWeight.w600)),
            const SizedBox(height: 8),
            for (final (i, step) in const [
              'E-postandaki bağlantıyı aç. Tarayıcıda CineMatch web sitesinde açılır.',
              'Yeni şifreni orada belirle. Bağlantı 60 dakika geçerlidir ve bir kez kullanılabilir.',
              'Uygulamaya dönüp yeni şifrenle giriş yap. Açık olan bütün oturumların kapanır.',
            ].indexed)
              Padding(
                padding: const EdgeInsets.only(bottom: 6),
                child: Text('${i + 1}. $step', style: CmType.body(c.fgMuted, size: 14)),
              ),
            const SizedBox(height: 6),
            Text('E-posta gelmezse gereksiz klasörüne bak ya da birkaç dakika sonra yeniden iste.', style: CmType.meta(c.fgSubtle)),
          ],
          const SizedBox(height: 10),
          CmButton(label: 'Girişe dön', variant: ButtonVariant.ghost, expand: true, onPressed: () => context.go('/login')),
        ],
      );
    }
    return AuthLayout(
      eyebrow: 'Şifremi unuttum',
      title: 'Şifreni',
      accent: 'sıfırla.',
      lead: 'Hesabının e-posta adresini yaz; sana yeni şifre belirleyebileceğin bir bağlantı gönderelim.',
      backdropIndex: 3,
      children: [
        if (_formError != null) ...[FormAlert(_formError!), const SizedBox(height: 18)],
        CmTextField(
          label: 'E-posta',
          controller: _email,
          keyboardType: TextInputType.emailAddress,
          textInputAction: TextInputAction.send,
          autofillHints: const [AutofillHints.email],
          onSubmitted: (_) => _submit(),
          error: _error,
          autofocus: true,
        ),
        const SizedBox(height: 22),
        CmButton(label: 'Bağlantı gönder', expand: true, size: ButtonSize.lg, busy: _busy, onPressed: _submit),
      ],
    );
  }
}

// ---- Yeni şifre --------------------------------------------------------------------------------------------------

class ResetPasswordScreen extends StatefulWidget {
  const ResetPasswordScreen({super.key, this.token});
  final String? token;

  @override
  State<ResetPasswordScreen> createState() => _ResetPasswordScreenState();
}

class _ResetPasswordScreenState extends State<ResetPasswordScreen> {
  final _password = TextEditingController();
  final _repeat = TextEditingController();
  String? _error, _repeatError, _formError;
  bool _busy = false, _done = false;

  @override
  void dispose() {
    _password.dispose();
    _repeat.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _error = validateNewPassword(_password.text);
      _repeatError = _repeat.text != _password.text ? 'Şifreler aynı değil.' : null;
      _formError = null;
    });
    if (_error != null || _repeatError != null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).api.resetPassword(widget.token ?? '', _password.text);
      if (mounted) setState(() => _done = true);
    } catch (e) {
      if (mounted) setState(() => _formError = errorMessage(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final signedIn = AppScope.of(context).signedIn;
    if (widget.token == null || widget.token!.isEmpty) {
      return AuthLayout(
        eyebrow: 'Yeni şifre',
        title: 'Bağlantı',
        accent: 'geçersiz.',
        lead: 'Bu sıfırlama bağlantısı eksik ya da süresi dolmuş. Yeni bir bağlantı isteyebilirsin.',
        children: [CmButton(label: 'Yeni bağlantı iste', expand: true, onPressed: () => context.go('/forgot-password'))],
      );
    }
    if (_done) {
      return AuthLayout(
        eyebrow: 'Yeni şifre',
        title: 'Şifren',
        accent: 'değişti.',
        lead: 'Güvenliğin için tüm cihazlardaki oturumların kapatıldı. Yeni şifrenle giriş yapabilirsin.',
        children: [
          CmButton(
            label: signedIn ? 'Ana sayfaya dön' : 'Giriş yap',
            expand: true,
            onPressed: () => context.go(signedIn ? '/home' : '/login'),
          ),
        ],
      );
    }
    return AuthLayout(
      eyebrow: 'Yeni şifre',
      title: 'Yeni bir',
      accent: 'şifre belirle.',
      children: [
        if (_formError != null) ...[FormAlert(_formError!), const SizedBox(height: 18)],
        CmTextField(
          label: 'Yeni şifre',
          controller: _password,
          obscure: true,
          textInputAction: TextInputAction.next,
          autofillHints: const [AutofillHints.newPassword],
          error: _error,
          helper: 'En az 8 karakter; harf ve rakam birlikte.',
        ),
        const SizedBox(height: 16),
        CmTextField(
          label: 'Yeni şifre (tekrar)',
          controller: _repeat,
          obscure: true,
          textInputAction: TextInputAction.done,
          onSubmitted: (_) => _submit(),
          error: _repeatError,
        ),
        const SizedBox(height: 22),
        CmButton(label: 'Şifreyi kaydet', expand: true, size: ButtonSize.lg, busy: _busy, onPressed: _submit),
      ],
    );
  }
}
