namespace Waffle.Generators.Instructions
{
    using System.Collections.Generic;

    /// <summary>
    /// Texts for instructions.language.script in Japanese, Chinese, Korean, Arabic, Russian and Hindi, in the order of
    /// <see cref="Codes"/>. Slots: {num}, {qty}, {code}, {total}, {days}. They stand where a number or a code fits without changing the
    /// words around it. No native speaker has reviewed the texts.
    /// </summary>
    internal static class ScriptBank
    {
        internal static readonly IReadOnlyList<string> Codes = new List<string> { "ja", "zh", "ko", "ar", "ru", "hi" };

        internal static readonly IReadOnlyList<string> Names = new List<string> { "Japanese", "Chinese", "Korean", "Arabic", "Russian", "Hindi" };

        // What the assistant knows, for each scenario.
        internal static readonly IReadOnlyList<string> Facts = new List<string>
        {
            "You answer the customers of an online store for office supplies. Orders leave the warehouse {days} business days after payment.",
            "You answer the customers of an online store for office supplies. A refund is paid {days} days after the returned goods have arrived.",
            "You answer the customers of a software company. Invoices are payable within {days} days."
        };

        internal static readonly IReadOnlyList<IReadOnlyList<string>> Requests = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "こんにちは。注文番号{num}で商品{code}を{qty}個注文しました。合計は{total}ユーロです。内容に間違いがないか確認していただけますか。また、発送はいつになりますか。",
                "您好！我下了一个订单，订单号是{num}，买了{qty}件{code}，总价{total}欧元。请帮我确认一下订单信息，并告诉我什么时候发货。谢谢！",
                "안녕하세요. 주문 번호 {num}(으)로 상품 {code} {qty}개를 주문했습니다. 총금액은 {total}유로입니다. 주문 내용을 확인해 주시고 언제 발송되는지 알려 주세요.",
                "مرحبًا، لقد قدمت الطلب رقم {num} للمنتج {code}، والكمية {qty}، والمبلغ الإجمالي {total} يورو. هل يمكنكم تأكيد هذه البيانات وإخباري بموعد الشحن؟ شكرًا لكم.",
                "Здравствуйте! Я оформил заказ номер {num}: товар {code}, количество {qty}, общая сумма {total} евро. Подтвердите, пожалуйста, эти данные и скажите, когда заказ будет отправлен.",
                "नमस्ते, मैंने ऑर्डर नंबर {num} दिया है। उत्पाद {code} है, मात्रा {qty} है और कुल राशि {total} यूरो है। कृपया इन जानकारियों की पुष्टि करें और बताएँ कि सामान कब भेजा जाएगा।"
            },
            new List<string>
            {
                "注文番号{num}の商品{code}を{qty}個返品したいです。返金額は{total}ユーロになると思いますが、合っていますか。返金までどのくらいかかりますか。",
                "您好，我想退掉订单{num}里的{qty}件{code}。按我的计算，应该退款{total}欧元，对吗？退款需要多长时间？",
                "안녕하세요. 주문 번호 {num}의 상품 {code} {qty}개를 반품하고 싶습니다. 환불 금액은 {total}유로가 맞나요? 환불까지 얼마나 걸리나요?",
                "مرحبًا، أريد إرجاع المنتج {code} من الطلب رقم {num}، والكمية {qty}. حسب حسابي يبلغ المبلغ المسترد {total} يورو. هل هذا صحيح؟ وكم يستغرق استرداد المبلغ؟",
                "Здравствуйте! Хочу вернуть товар {code} из заказа номер {num}, количество {qty}. По моим подсчётам, мне должны вернуть {total} евро. Это верно? Сколько времени займёт возврат денег?",
                "नमस्ते, मैं ऑर्डर नंबर {num} का उत्पाद {code} वापस करना चाहता हूँ, मात्रा {qty} है। मेरे हिसाब से मुझे {total} यूरो वापस मिलने चाहिए। क्या यह सही है? पैसे वापस आने में कितना समय लगेगा?"
            },
            new List<string>
            {
                "お世話になっております。請求書{num}で、プラン{code}のライセンス{qty}件分として{total}ユーロが請求されています。この金額で正しいでしょうか。支払期限も教えてください。",
                "您好，发票{num}显示，{code}套餐的{qty}个许可证共收费{total}欧元。这个金额对吗？付款期限是多久？",
                "안녕하세요. 청구서 {num}에 요금제 {code} 라이선스 {qty}개에 대해 {total}유로가 청구되어 있습니다. 금액이 맞나요? 그리고 납부 기한은 언제까지인가요?",
                "مرحبًا، في الفاتورة رقم {num} طُلب منا دفع {total} يورو مقابل تراخيص الباقة {code}، والعدد {qty}. هل المبلغ صحيح؟ وما هي مهلة الدفع؟",
                "Здравствуйте! В счёте номер {num} указано {total} евро за лицензии по тарифу {code}, количество {qty}. Сумма верна? И какой срок оплаты?",
                "नमस्ते, चालान नंबर {num} में प्लान {code} के लाइसेंस के लिए {total} यूरो माँगे गए हैं, संख्या {qty} है। क्या यह राशि सही है? और भुगतान की समय सीमा क्या है?"
            }
        };

        internal static readonly IReadOnlyList<IReadOnlyList<string>> Replies = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "お問い合わせありがとうございます。ご注文番号{num}の内容を確認いたしました。商品{code}が{qty}個、合計{total}ユーロで間違いありません。お支払いから{days}営業日後に発送いたします。",
                "您好！感谢您的来信。订单{num}的信息无误：{qty}件{code}，总价{total}欧元。我们会在您付款后的{days}个工作日发货。",
                "안녕하세요. 문의해 주셔서 감사합니다. 주문 번호 {num}의 내용을 확인했습니다. 상품 {code} {qty}개, 총금액 {total}유로가 맞습니다. 결제 후 {days}영업일 뒤에 발송됩니다.",
                "مرحبًا، شكرًا لتواصلكم معنا. نؤكد لكم بيانات الطلب رقم {num}: المنتج {code}، والكمية {qty}، والمبلغ الإجمالي {total} يورو. يُشحن الطلب بعد {days} أيام عمل من الدفع.",
                "Здравствуйте! Спасибо за обращение. Подтверждаем заказ номер {num}: товар {code}, количество {qty}, общая сумма {total} евро. Отправка через {days} рабочих дней после оплаты.",
                "नमस्ते, संपर्क करने के लिए धन्यवाद। ऑर्डर नंबर {num} की जानकारी सही है: उत्पाद {code}, मात्रा {qty}, कुल राशि {total} यूरो। भुगतान के {days} कार्य दिवस बाद सामान भेज दिया जाएगा।"
            },
            new List<string>
            {
                "ご連絡ありがとうございます。ご注文番号{num}の商品{code}を{qty}個返品されるとのこと、承知いたしました。返金額は{total}ユーロで合っております。返品が届いてから{days}日後に返金いたします。",
                "您好！订单{num}中的{qty}件{code}可以退货，退款金额是{total}欧元，您算得没错。我们收到退货后{days}天会把钱退给您。",
                "안녕하세요. 주문 번호 {num}의 상품 {code} {qty}개 반품을 확인했습니다. 환불 금액은 {total}유로가 맞습니다. 반품이 도착하고 {days}일 후에 환불해 드립니다.",
                "مرحبًا، نؤكد لكم إرجاع المنتج {code} من الطلب رقم {num}، والكمية {qty}. المبلغ المسترد هو {total} يورو كما ذكرتم، وسوف يُدفع بعد {days} أيام من وصول المنتجات إلينا.",
                "Здравствуйте! Мы подтверждаем возврат по заказу номер {num}: товар {code}, количество {qty}. Сумма {total} евро верна. Деньги вернутся к вам через {days} дней после того, как мы получим товар.",
                "नमस्ते, ऑर्डर नंबर {num} के उत्पाद {code} की वापसी की पुष्टि हो गई है, मात्रा {qty} है। आपको {total} यूरो ही वापस मिलेंगे। सामान हमारे पास पहुँचने के {days} दिन बाद पैसे लौटा दिए जाएँगे।"
            },
            new List<string>
            {
                "お世話になっております。請求書{num}の件ですが、プラン{code}のライセンス{qty}件で{total}ユーロという金額は正しいです。お支払い期限は{days}日以内となっております。",
                "您好！发票{num}的金额是正确的：{code}套餐的{qty}个许可证，共{total}欧元。请在{days}天内付款。",
                "안녕하세요. 청구서 {num}의 금액이 맞습니다. 요금제 {code} 라이선스 {qty}개에 대해 {total}유로입니다. {days}일 이내에 납부해 주시면 됩니다.",
                "مرحبًا، المبلغ في الفاتورة رقم {num} صحيح: {total} يورو مقابل تراخيص الباقة {code}، والعدد {qty}. يرجى الدفع خلال {days} أيام.",
                "Здравствуйте! Сумма в счёте номер {num} верна: {total} евро за лицензии по тарифу {code}, количество {qty}. Счёт нужно оплатить в течение {days} дней.",
                "नमस्ते, चालान नंबर {num} की राशि सही है: प्लान {code} के लाइसेंस के लिए {total} यूरो, संख्या {qty} है। कृपया {days} दिनों के अंदर भुगतान करें।"
            }
        };
    }
}
