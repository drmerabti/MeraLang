#!/usr/bin/env python3
"""Writes src/MeraLang.App/Strings/<code>.json from the table below."""
import json
import pathlib

CODES = "ar en fr es pt de zh ru tr ja".split()

TABLE = {
"nav_general": ["عام","General","Général","General","Geral","Allgemein","常规","Общие","Genel","全般"],
"nav_correction": ["التصحيح","Correction","Correction","Corrección","Correção","Korrektur","纠正","Исправление","Düzeltme","修正"],
"nav_pro": ["Pro","Pro","Pro","Pro","Pro","Pro","Pro","Pro","Pro","Pro"],
"nav_about": ["حول","About","À propos","Acerca de","Sobre","Info","关于","О программе","Hakkında","情報"],
"language": ["لغة الواجهة","Interface language","Langue de l'interface","Idioma de la interfaz","Idioma da interface","Oberflächensprache","界面语言","Язык интерфейса","Arayüz dili","表示言語"],
"enabled": ["التصحيح التلقائي","Automatic correction","Correction automatique","Corrección automática","Correção automática","Automatische Korrektur","自动纠正","Автоматическое исправление","Otomatik düzeltme","自動修正"],
"startup": ["التشغيل مع بدء Windows","Start with Windows","Lancer au démarrage de Windows","Iniciar con Windows","Iniciar com o Windows","Mit Windows starten","开机时启动","Запускать вместе с Windows","Windows ile başlat","Windows 起動時に開始"],
"theme": ["المظهر","Theme","Thème","Tema","Tema","Design","主题","Тема","Tema","テーマ"],
"theme_system": ["حسب النظام","Use system setting","Paramètre système","Usar el del sistema","Usar o do sistema","Systemeinstellung","跟随系统","Как в системе","Sistem ayarı","システム設定"],
"theme_light": ["فاتح","Light","Clair","Claro","Claro","Hell","浅色","Светлая","Açık","ライト"],
"theme_dark": ["داكن","Dark","Sombre","Oscuro","Escuro","Dunkel","深色","Тёмная","Koyu","ダーク"],
"typing_languages": ["لغات الكتابة","Typing languages","Langues de saisie","Idiomas de escritura","Idiomas de digitação","Eingabesprachen","输入语言","Языки набора","Yazım dilleri","入力言語"],
"typing_languages_hint": ["تظهر لوحات المفاتيح المثبتة في Windows فقط. اللغة المطفأة لا تُحمَّل في الذاكرة.","Only keyboard layouts installed in Windows are listed. A language that is off is not loaded into memory.","Seuls les claviers installés dans Windows sont listés. Une langue désactivée n'est pas chargée en mémoire.","Solo aparecen los teclados instalados en Windows. Un idioma desactivado no se carga en memoria.","Só aparecem os teclados instalados no Windows. Um idioma desativado não é carregado na memória.","Nur in Windows installierte Tastaturlayouts werden angezeigt. Eine deaktivierte Sprache wird nicht in den Speicher geladen.","仅列出 Windows 中已安装的键盘布局。关闭的语言不会载入内存。","Показаны только раскладки, установленные в Windows. Отключённый язык не загружается в память.","Yalnızca Windows'ta yüklü klavye düzenleri listelenir. Kapalı dil belleğe yüklenmez.","Windows にインストールされた配列のみ表示します。オフの言語はメモリに読み込みません。"],
"layouts_warning": ["يلزم لغتان مفعّلتان على الأقل. أضف لغة من إعدادات Windows ← الوقت واللغة.","At least two languages must be on. Add one in Windows Settings > Time & language.","Au moins deux langues doivent être activées. Ajoutez-en une dans Paramètres Windows > Heure et langue.","Debe haber al menos dos idiomas activados. Añada uno en Configuración de Windows > Hora e idioma.","Pelo menos dois idiomas devem estar ativados. Adicione um em Configurações do Windows > Hora e idioma.","Mindestens zwei Sprachen müssen aktiv sein. Fügen Sie eine unter Windows-Einstellungen > Zeit und Sprache hinzu.","至少需要启用两种语言。请在 Windows 设置 > 时间和语言中添加。","Должно быть включено не менее двух языков. Добавьте язык в Параметры Windows > Время и язык.","En az iki dil açık olmalı. Windows Ayarları > Zaman ve dil bölümünden ekleyin.","2 つ以上の言語をオンにする必要があります。Windows の設定 > 時刻と言語 で追加してください。"],
"lang_Arabic": ["العربية","Arabic","Arabe","Árabe","Árabe","Arabisch","阿拉伯语","Арабский","Arapça","アラビア語"],
"lang_French": ["الفرنسية","French","Français","Francés","Francês","Französisch","法语","Французский","Fransızca","フランス語"],
"lang_English": ["الإنجليزية","English","Anglais","Inglés","Inglês","Englisch","英语","Английский","İngilizce","英語"],
"lang_Spanish": ["الإسبانية","Spanish","Espagnol","Español","Espanhol","Spanisch","西班牙语","Испанский","İspanyolca","スペイン語"],
"lang_German": ["الألمانية","German","Allemand","Alemán","Alemão","Deutsch","德语","Немецкий","Almanca","ドイツ語"],
"lang_Turkish": ["التركية","Turkish","Turc","Turco","Turco","Türkisch","土耳其语","Турецкий","Türkçe","トルコ語"],
"lang_Russian": ["الروسية","Russian","Russe","Ruso","Russo","Russisch","俄语","Русский","Rusça","ロシア語"],
"lang_Persian": ["الفارسية","Persian","Persan","Persa","Persa","Persisch","波斯语","Персидский","Farsça","ペルシア語"],
"switch_only": ["تبديل اللغة فقط","Switch layout only","Changer de clavier uniquement","Solo cambiar el teclado","Apenas trocar o teclado","Nur Layout wechseln","仅切换键盘布局","Только переключать раскладку","Yalnızca klavye düzenini değiştir","配列の切り替えのみ"],
"switch_only_hint": ["لا يُستبدل النص المكتوب.","The typed text is not replaced.","Le texte saisi n'est pas remplacé.","El texto escrito no se sustituye.","O texto digitado não é substituído.","Der getippte Text wird nicht ersetzt.","不替换已输入的文字。","Набранный текст не заменяется.","Yazılan metin değiştirilmez.","入力した文字は置き換えません。"],
"revert_key": ["مفتاح التراجع","Revert key","Touche d'annulation","Tecla para deshacer","Tecla para desfazer","Rückgängig-Taste","撤销键","Клавиша отмены","Geri alma tuşu","元に戻すキー"],
"revert_hint": ["اضغطه مباشرة بعد التصحيح. Delete لإلغائه.","Press right after a correction. Delete clears it.","À presser juste après une correction. Suppr pour l'effacer.","Púlsela justo después de una corrección. Supr la borra.","Pressione logo após uma correção. Delete a remove.","Direkt nach einer Korrektur drücken. Entf löscht sie.","纠正后立即按下。按 Delete 清除。","Нажмите сразу после исправления. Delete: убрать.","Düzeltmeden hemen sonra basın. Delete ile kaldırın.","修正の直後に押します。Delete で解除。"],
"skip_terminals": ["عدم التصحيح في نوافذ الأوامر (Terminal)","Do not correct in terminals","Ne pas corriger dans les terminaux","No corregir en terminales","Não corrigir em terminais","Nicht in Terminals korrigieren","不在终端中纠正","Не исправлять в терминалах","Terminallerde düzeltme","ターミナルでは修正しない"],
"pro_buy": ["شراء Pro","Get Pro","Obtenir Pro","Obtener Pro","Obter Pro","Pro holen","获取 Pro","Купить Pro","Pro'yu al","Pro を入手"],
"pro_info": ["دفعة واحدة من Microsoft Store، دون اشتراك.","One-time purchase in the Microsoft Store. No subscription.","Achat unique dans le Microsoft Store. Sans abonnement.","Compra única en Microsoft Store. Sin suscripción.","Compra única na Microsoft Store. Sem assinatura.","Einmaliger Kauf im Microsoft Store. Kein Abo.","在 Microsoft Store 一次性购买，无需订阅。","Разовая покупка в Microsoft Store. Без подписки.","Microsoft Store'da tek seferlik satın alma. Abonelik yok.","Microsoft Store での買い切り。サブスクリプションなし。"],
"convert_key": ["تحويل النص المحدد","Convert selected text","Convertir le texte sélectionné","Convertir el texto seleccionado","Converter o texto selecionado","Markierten Text umwandeln","转换所选文字","Преобразовать выделенный текст","Seçili metni dönüştür","選択した文字を変換"],
"toggle_key": ["تشغيل/إيقاف التصحيح","Turn correction on or off","Activer ou désactiver la correction","Activar o desactivar la corrección","Ativar ou desativar a correção","Korrektur ein- oder ausschalten","开启或关闭纠正","Включить или выключить исправление","Düzeltmeyi aç veya kapat","修正のオン/オフ"],
"excluded_apps": ["البرامج المستثناة","Excluded apps","Applications exclues","Aplicaciones excluidas","Aplicativos excluídos","Ausgeschlossene Apps","排除的应用","Исключённые приложения","Hariç tutulan uygulamalar","除外するアプリ"],
"excluded_hint": ["اسم ملف في كل سطر، مثل code.exe","One file name per line, for example code.exe","Un nom de fichier par ligne, par exemple code.exe","Un nombre de archivo por línea, por ejemplo code.exe","Um nome de arquivo por linha, por exemplo code.exe","Ein Dateiname pro Zeile, zum Beispiel code.exe","每行一个文件名，例如 code.exe","Одно имя файла в строке, например code.exe","Her satıra bir dosya adı, örneğin code.exe","1 行に 1 つのファイル名（例: code.exe）"],
"never_words": ["كلمات لا تُصحَّح أبداً","Words never to correct","Mots à ne jamais corriger","Palabras que nunca se corrigen","Palavras que nunca são corrigidas","Nie zu korrigierende Wörter","永不纠正的词语","Слова, которые не исправлять","Asla düzeltilmeyecek sözcükler","修正しない単語"],
"always_words": ["كلمات يجب التعرف عليها دائماً","Words always to recognise","Mots à toujours reconnaître","Palabras que se reconocen siempre","Palavras sempre reconhecidas","Immer zu erkennende Wörter","始终识别的词语","Слова, которые всегда распознавать","Her zaman tanınacak sözcükler","常に認識する単語"],
"statistics": ["عدد التصحيحات","Corrections made","Corrections effectuées","Correcciones realizadas","Correções feitas","Durchgeführte Korrekturen","纠正次数","Выполнено исправлений","Yapılan düzeltmeler","修正回数"],
"reset": ["تصفير","Reset","Réinitialiser","Restablecer","Redefinir","Zurücksetzen","重置","Сбросить","Sıfırla","リセット"],
"privacy": ["يعمل دون اتصال. لا يُحفظ ما تكتبه ولا يُرسل إلى أي مكان. حقول كلمات المرور متجاهلة.","Works offline. What you type is never saved or sent anywhere. Password fields are skipped.","Fonctionne hors ligne. Votre saisie n'est jamais enregistrée ni envoyée. Les champs de mot de passe sont ignorés.","Funciona sin conexión. Lo que escribe nunca se guarda ni se envía. Se omiten los campos de contraseña.","Funciona offline. O que você digita nunca é salvo nem enviado. Campos de senha são ignorados.","Funktioniert offline. Ihre Eingaben werden nie gespeichert oder gesendet. Kennwortfelder werden übersprungen.","离线运行。您输入的内容不会被保存或发送。密码框会被忽略。","Работает без интернета. Набранный текст не сохраняется и никуда не отправляется. Поля паролей пропускаются.","Çevrimdışı çalışır. Yazdıklarınız kaydedilmez ve gönderilmez. Parola alanları atlanır.","オフラインで動作します。入力内容は保存も送信もされません。パスワード欄は対象外です。"],
"credits": ["المصادر","Credits","Crédits","Créditos","Créditos","Danksagungen","致谢","Благодарности","Emeği geçenler","クレジット"],
"press_key": ["اضغط المفتاح… (Esc للإلغاء)","Press a key… (Esc cancels)","Appuyez… (Échap annule)","Pulse una tecla… (Esc cancela)","Pressione… (Esc cancela)","Taste drücken… (Esc: Abbruch)","请按键…（Esc 取消）","Нажмите… (Esc: отмена)","Tuşa basın… (Esc iptal)","キーを押す…（Esc で中止）"],
"none": ["لا شيء","None","Aucune","Ninguna","Nenhuma","Keine","无","Нет","Yok","なし"],
"tray_paused": ["متوقف","Paused","En pause","En pausa","Em pausa","Angehalten","已暂停","Приостановлено","Duraklatıldı","一時停止中"],
"tray_settings": ["الإعدادات","Settings","Paramètres","Configuración","Configurações","Einstellungen","设置","Параметры","Ayarlar","設定"],
"pro_active": ["Pro مُفعّل","Pro active","Pro activé","Pro activo","Pro ativo","Pro aktiv","Pro 已启用","Pro активирован","Pro etkin","Pro 有効"],
"pro_locked": ["هذه الميزة ضمن Pro","This feature is part of Pro","Cette fonction fait partie de Pro","Esta función es de Pro","Este recurso faz parte do Pro","Diese Funktion gehört zu Pro","此功能属于 Pro","Эта функция входит в Pro","Bu özellik Pro'ya dahildir","この機能は Pro に含まれます"],
"col_free": ["مجاني","Free","Gratuit","Gratis","Grátis","Kostenlos","免费","Бесплатно","Ücretsiz","無料"],
"f_languages": ["8 لغات كتابة","8 typing languages","8 langues de saisie","8 idiomas de escritura","8 idiomas de digitação","8 Eingabesprachen","8 种输入语言","8 языков набора","8 yazım dili","8 つの入力言語"],
"f_interface": ["مظهر فاتح وداكن، 10 لغات واجهة","Light and dark, 10 interface languages","Clair et sombre, 10 langues d'interface","Claro y oscuro, 10 idiomas de interfaz","Claro e escuro, 10 idiomas de interface","Hell und dunkel, 10 Oberflächensprachen","浅色和深色，10 种界面语言","Светлая и тёмная темы, 10 языков","Açık ve koyu, 10 arayüz dili","ライトとダーク、10 の表示言語"],
"f_dictionary": ["قاموس شخصي","Personal dictionary","Dictionnaire personnel","Diccionario personal","Dicionário pessoal","Persönliches Wörterbuch","个人词典","Личный словарь","Kişisel sözlük","ユーザー辞書"],
"close": ["إغلاق","Close","Fermer","Cerrar","Fechar","Schließen","关闭","Закрыть","Kapat","閉じる"],
"yes": ["نعم","Included","Inclus","Incluido","Incluído","Enthalten","包含","Есть","Var","あり"],
"no": ["لا","Not included","Non inclus","No incluido","Não incluído","Nicht enthalten","不包含","Нет","Yok","なし"],
"test_purchase": ["نسخة اختبار: لن يُدفع أي مبلغ. هل تريد محاكاة شراء Pro؟","Test build: nothing will be charged. Simulate buying Pro?","Version de test : aucun paiement. Simuler l'achat de Pro ?","Versión de prueba: no se cobra nada. ¿Simular la compra de Pro?","Versão de teste: nada será cobrado. Simular a compra do Pro?","Testversion: Es wird nichts berechnet. Kauf von Pro simulieren?","测试版本：不会扣费。模拟购买 Pro？","Тестовая сборка: оплата не взимается. Имитировать покупку Pro?","Test sürümü: ücret alınmaz. Pro satın alımı taklit edilsin mi?","テスト版です。料金はかかりません。Pro の購入を再現しますか？"],
"test_reset": ["العودة إلى المجاني (اختبار)","Back to Free (test)","Revenir à Gratuit (test)","Volver a Gratis (prueba)","Voltar ao Grátis (teste)","Zurück zu Kostenlos (Test)","恢复为免费版（测试）","Вернуться к бесплатной (тест)","Ücretsize dön (test)","無料版に戻す（テスト）"],
"tray_exit": ["خروج","Exit","Quitter","Salir","Sair","Beenden","退出","Выход","Çıkış","終了"],
}

target = pathlib.Path(__file__).resolve().parent.parent / "src/MeraLang.App/Strings"
for index, code in enumerate(CODES):
    strings = {key: values[index] for key, values in TABLE.items() if len(values) == len(CODES)}
    assert len(strings) == len(TABLE), "a row is missing a language"
    (target / f"{code}.json").write_text(json.dumps(strings, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
