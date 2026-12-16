namespace PortalShift
{
    public static class Campaign
    {
        // Hand-authored paths, not movement scripts. XY pairs are emitter, turns, receiver.
        // A > splits the ray in travel order. Up/right means blue to orange,
        // left/down orange to blue. The other blue sockets follow the path.
        // The last cube dock is clear. Aligned mirrors already face the right way on reset.
        public static Level[] Levels { get; } =
        {
            // One source. The portal and its exit can both be part of a turn.
            new Level("Первый луч", "00 20 22>03 53", "42"),
            new Level("Обратный ход", "54 04>33 30 50", "13 43"),
            new Level("За порталом", "00 20 22>03 33 34 54", "42", aligned: "33"),
            new Level("Лестница", "04 02 32 34>00 40 41 51", "14 44", aligned: "40"),
            new Level("Заслонка", "00 30 33>04 54", "23", cubeDocks: "10 41"),
            new Level("Спуск", "50 20 22>03 43 41 51", "12 32", cubeDocks: "42 14", aligned: "43"),
            new Level("Ложный след", "01 11 13 33 34>00 40 42 52", "04 44", cubeDocks: "23 20 21", aligned: "13 40", spare: "50 22 53", pairs: 1),
            new Level("Перехлёст", "00 40 42 22 24>03 33 31 51", "14 34", cubeDocks: "10 32 11", aligned: "40 33", spare: "21 52 04", pairs: 1),
            new Level("Обратная тяга", "54 34 33 53", "12 32", cubeDocks: "31 14", bridge: "50 40 41 01>22 20 00", aligned: "34 41", spare: "30 51 02 04", pairs: 2),
            new Level("Ножницы", "00 10 12 32 34>44 54", "14 24", cubeDocks: "41 22 01", bridge: "50 40 43 23 21", aligned: "10 40", spare: "20 31 52 03", pairs: 2),
            new Level("Инверсия", "04 02 32 30 50", "24 54", cubeDocks: "31 23 41", bridge: "01 11 13 43 44>00 20", aligned: "32 30 43", spare: "51 42 14 53", pairs: 2),
            new Level("Противоток", "50 40 42 22 24>03 53", "14 34", cubeDocks: "32 41 01", bridge: "00 10 11 31 30", aligned: "42 10", spare: "20 51 02 12", pairs: 3),
            new Level("Общая грань", "00 10 12>03 33 34", "02 32", cubeDocks: "11 43 14", bridge: "53 33 31 51", link: "50 20 22 42 44", aligned: "33 22", spare: "01 04 24 54", pairs: 2),
            new Level("Разъезд", "00 20 21 51", "24 44", cubeDocks: "31 22 11", bridge: "04 14 13 33 34>02 52", link: "50 40 43 53", aligned: "21 13 43", spare: "30 01 03 54", pairs: 3),
            new Level("Тройной узел", "50 30 32 52 53 43", "14 44", cubeDocks: "31 12 41", bridge: "00 20 22 02 03", link: "01 11 13 33 34>04 24", aligned: "32 53 20 11", spare: "51 54", pairs: 4),
            new Level("Пересадка", "01", "44", "14 24 10 04 11 32 34 20 31 03 54", "23 41 00", "53 12 33", "52D 30R 42R", initial: 128, pairs: 1),
            new Level("Развязка", "01", "24", "32 34 54 23 14 04 33 42 30 43 21", "22 03 10", "31 44 40", "20L 53D 50R", initial: 1409, pairs: 4),
            new Level("Три рубежа", "02", "24", "13 34 20 11 00 54 31 01 51 50 12", "41 23 04", "22 44 40", "52U 53D 30L", initial: 396, pairs: 4),
            new Level("Лабиринт", "00", "03", "31 23 52 51 44 14 53 24 10 42 02", "04 11 50", "43 12 41", "32L 33R 30D", initial: 898, pairs: 4),
            new Level("Последний рейс", "01", "03", "53 34 40 50 02 20 30 44 24 21 04", "12 41 43", "23 51 42", "13R 52U 54R", initial: 772, pairs: 4),
        };
    }
}
