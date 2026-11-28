using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Стартовые письма из документа. Тексты и таблицы повторяют GDD.
    /// </summary>
    public static class LetterDefaults
    {
        public static List<LetterContent> BuildDay1(ShiftManager shift)
        {
            return new List<LetterContent>
            {
                new LetterContent
                {
                    title = "Обучение",
                    tag = "training",
                    from = "Отдел кадров Chassis Depot",
                    body = "Добрый день, новый сотрудник! Добро пожаловать в нашу компанию. Ваша задача - проверять маркировки, добавлять нужные и выдавать заказы. Ниже - подробнее о вашей работе.\n" +
                           "В вашей комнате есть несколько важных точек. На подушку приходят новые посылки: проверяйте наличие маркировок и приклеивайте нужные. У вас есть два стола. На одном из них компьютер - в нем есть приложение, которое покажет заказ клиента. На втором - скотч и канцелярский нож, используйте их для распаковки и запаковки заказов. Стеллаж можете использовать для своих целей.\n" +
                           "Код, который вам дают клиенты, используйте для определения нужного заказа. Сравнивайте маркировки - если подходит, выдавайте.\n" +
                           "Это вся основная информация. Отдел кадров Chassis Depot желает удачи на работе."
                },
                new LetterContent
                {
                    title = "Пересборка",
                    tag = "repack",
                    from = "Отдел кадров Chassis Depot",
                    body = "К вам могут заглянуть клиенты, чей заказ был утерян или не пришел. Вы можете отказать им в выдаче - штраф вы не получите. Но для повышения репутации вы можете собрать их заказ. Распакуйте списанные коробки из корзины, и в одной из них соберите заказ клиента. Учтите - маркировки должны совпадать. Если заказ будет собран верно, и клиент ничего не заметит - вы получите репутацию у начальства. Если будет допущена ошибка - вам придет штраф.\n" +
                           "Будьте осторожны. Отдел кадров Chassis Depot."
                },
                new LetterContent
                {
                    title = "Маркировка стран",
                    tag = "country",
                    from = "Отдел кадров Chassis Depot",
                    body = "Для прикрепления данной маркировки необходимо вскрыть коробку, определить наполнение, сравнить с информацией ниже и приклеить подходящую наклейку.",
                    table = BuildCountryTable()
                },
                new LetterContent
                {
                    title = "Маркировка веса",
                    tag = "weight",
                    from = "Отдел кадров Chassis Depot",
                    body = "Для прикрепления данной маркировки необходимо поставить коробку на весы и приклеить подходящую наклейку.",
                    table = BuildWeightTable()
                }
            };
        }

        public static List<LetterContent> BuildDay2(ShiftManager shift)
        {
            return new List<LetterContent>
            {
                new LetterContent
                {
                    title = "Маркировка деталей",
                    tag = "details",
                    from = "Отдел кадров Chassis Depot",
                    body = "Для прикрепления данной маркировки необходимо вскрыть коробку, определить наполнение, сравнить с информацией ниже и приклеить подходящую наклейку. Детали, прикрепленные к определенному телефону, считаются приоритетными.",
                    table = BuildPartsTable()
                }
            };
        }

        static LetterTable BuildCountryTable()
        {
            return new LetterTable
            {
                title = "Страны",
                columns = new[] { "Страна", "Вольт-Кремния", "Фокалис", "Люминея" },
                rows = new[]
                {
                    new LetterTableRow
                    {
                        label = "Комплектующие",
                        cells = new[]
                        {
                            new LetterTableCell { text = "Аккумулятор, Чипы, Блок питания" },
                            new LetterTableCell { text = "Нафин глиф, Хайлайт, ЛицоАйди, Камеры" },
                            new LetterTableCell { text = "Декор, Сам-пэн, Экран" }
                        }
                    },
                    new LetterTableRow
                    {
                        label = "Наклейка",
                        cells = new[]
                        {
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell()
                        }
                    }
                }
            };
        }

        static LetterTable BuildWeightTable()
        {
            return new LetterTable
            {
                title = "",
                columns = new[] { "Вес", "1 килограмма", "2 килограмма", "3 килограмма", "4 килограмма", "5 килограмма" },
                rows = new[]
                {
                    new LetterTableRow
                    {
                        label = "Наклейка",
                        cells = new[]
                        {
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell()
                        }
                    }
                }
            };
        }

        static LetterTable BuildPartsTable()
        {
            return new LetterTable
            {
                title = "Детали",
                columns = new[] { "Тип", "Общие", "йаФон", "Самсунь", "Пихель", "Нафин" },
                rows = new[]
                {
                    new LetterTableRow
                    {
                        label = "Комплектующие",
                        cells = new[]
                        {
                            new LetterTableCell { text = "блок питания, экран, аккумулятор, камеры" },
                            new LetterTableCell { text = "А20, ЛицоАйди" },
                            new LetterTableCell { text = "Snap 8 elite, Сам-пэн" },
                            new LetterTableCell { text = "X6, Хайлайт" },
                            new LetterTableCell { text = "Коробка с декоративными элементами, Нафин Глиф" }
                        }
                    },
                    new LetterTableRow
                    {
                        label = "Наклейка",
                        cells = new[]
                        {
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell(),
                            new LetterTableCell()
                        }
                    }
                }
            };
        }
    }
}
