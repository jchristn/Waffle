namespace Waffle.Generators.Instructions
{
    using System.Collections.Generic;

    /// <summary>
    /// Texts for instructions.language.cross in German, French, Spanish, Russian, Japanese and Chinese, in the order of <see cref="Codes"/>.
    /// No native speaker has reviewed them.
    /// </summary>
    internal static class CrossBank
    {
        internal static readonly IReadOnlyList<string> Codes = new List<string> { "de", "fr", "es", "ru", "ja", "zh" };

        // The rules of the levels, each level one more. Slots: {w} weight, {land} country, {d} day of the month.
        internal static readonly IReadOnlyList<IReadOnlyList<string>> Rules = new List<IReadOnlyList<string>>
        {
            new List<string>
            {
                "Bestellungen, die schwerer als {w} kg sind, gehen mit der Bahn.",
                "Bestellungen nach {land} gehen nie mit der Bahn.",
                "Zerbrechliche Ware geht auch dann mit der Bahn, wenn sie leichter ist.",
                "Was nach dem {d}. des Monats bezahlt wurde, bleibt bis zum nächsten Monat im Lager und geht nicht mit der Bahn.",
                "Für Stammkunden gilt diese Wartezeit nicht."
            },
            new List<string>
            {
                "Les commandes de plus de {w} kg partent par le train.",
                "Les commandes à destination du pays suivant ne partent jamais par le train : {land}.",
                "Les marchandises fragiles partent par le train même si elles sont plus légères.",
                "Les commandes payées après le {d} du mois restent à l'entrepôt jusqu'au mois suivant et ne partent pas par le train.",
                "Ce délai ne s'applique pas aux clients réguliers."
            },
            new List<string>
            {
                "Los pedidos de más de {w} kg salen en tren.",
                "Los pedidos con destino a {land} nunca salen en tren.",
                "La mercancía frágil sale en tren aunque pese menos.",
                "Los pedidos pagados después del día {d} del mes se quedan en el almacén hasta el mes siguiente y no salen en tren.",
                "Esa espera no se aplica a los clientes habituales."
            },
            new List<string>
            {
                "Заказы тяжелее {w} кг отправляются поездом.",
                "Заказы в следующую страну никогда не отправляются поездом: {land}.",
                "Хрупкий товар отправляется поездом, даже если он легче.",
                "Заказы, оплаченные после {d}-го числа месяца, остаются на складе до следующего месяца и поездом не отправляются.",
                "На постоянных клиентов это ожидание не распространяется."
            },
            new List<string>
            {
                "{w}kgを超える注文は鉄道で送ります。",
                "{land}行きの注文は、決して鉄道では送りません。",
                "割れ物は、それより軽くても鉄道で送ります。",
                "毎月{d}日より後に支払われた注文は、翌月まで倉庫に置き、鉄道では送りません。",
                "常連のお客様の注文は、この待ち時間の対象外です。"
            },
            new List<string>
            {
                "重量超过{w}公斤的订单用火车发运。",
                "发往{land}的订单一律不用火车发运。",
                "易碎品即使重量较轻，也用火车发运。",
                "每月{d}日之后付款的订单在仓库存放到下个月，不用火车发运。",
                "老客户的订单不受这个等待期的限制。"
            }
        };

        // Norway, Poland and Spain.
        internal static readonly IReadOnlyList<IReadOnlyList<string>> Countries = new List<IReadOnlyList<string>>
        {
            new List<string> { "Norwegen", "Polen", "Spanien" },
            new List<string> { "Norvège", "Pologne", "Espagne" },
            new List<string> { "Noruega", "Polonia", "España" },
            new List<string> { "Норвегия", "Польша", "Испания" },
            new List<string> { "ノルウェー", "ポーランド", "スペイン" },
            new List<string> { "挪威", "波兰", "西班牙" }
        };

        // One line for an order. Slots: {id}, {w}, {land}, {fragile}, {d}, {customer}.
        internal static readonly IReadOnlyList<string> Orders = new List<string>
        {
            "Bestellung {id}: {w} kg, Ziel: {land}, {fragile}, bezahlt am {d}. des Monats, {customer}",
            "Commande {id} : {w} kg, destination : {land}, {fragile}, payée le {d} du mois, {customer}",
            "Pedido {id}: {w} kg, destino: {land}, {fragile}, pagado el día {d} del mes, {customer}",
            "Заказ {id}: {w} кг, страна назначения: {land}, {fragile}, оплачен {d}-го числа, {customer}",
            "注文{id}：{w}kg、届け先：{land}、{fragile}、支払日：{d}日、{customer}",
            "订单{id}：{w}公斤，目的地：{land}，{fragile}，付款日期：{d}日，{customer}"
        };

        // Not fragile and fragile.
        internal static readonly IReadOnlyList<IReadOnlyList<string>> Fragile = new List<IReadOnlyList<string>>
        {
            new List<string> { "nicht zerbrechlich", "zerbrechlich" },
            new List<string> { "non fragile", "fragile" },
            new List<string> { "no frágil", "frágil" },
            new List<string> { "не хрупкий", "хрупкий" },
            new List<string> { "割れ物ではない", "割れ物" },
            new List<string> { "非易碎品", "易碎品" }
        };

        // New and regular customer.
        internal static readonly IReadOnlyList<IReadOnlyList<string>> Customers = new List<IReadOnlyList<string>>
        {
            new List<string> { "Neukunde", "Stammkunde" },
            new List<string> { "nouveau client", "client régulier" },
            new List<string> { "cliente nuevo", "cliente habitual" },
            new List<string> { "новый клиент", "постоянный клиент" },
            new List<string> { "新規のお客様", "常連のお客様" },
            new List<string> { "新客户", "老客户" }
        };
    }
}
