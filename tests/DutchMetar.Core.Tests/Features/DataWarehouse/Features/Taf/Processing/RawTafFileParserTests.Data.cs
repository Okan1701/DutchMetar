namespace DutchMetar.Core.Tests.Features.DataWarehouse.Features.Taf.Processing;

public partial class RawTafFileParserTests
{
    private const string EhrdTafPayload = """
        ZCZC
        FT150500 EHRD
        TAF EHRD 150458Z 1506/1612 03006KT CAVOK
            PROB30 TEMPO 1506/1511 -SHRA FEW080CB
            BECMG 1512/1514 02012KT
            BECMG 1519/1521 02006KT=
        """;

    private const string TncbTafPayload = """
        ZCZC
        FT150527 TNCB
        TAF TNCB 150458Z 1506/1612 08012KT 9999 FEW018
            PROB30 TEMPO 1512/1522 6000 SHRA SCT016CB
            PROB40 TEMPO 1606/1612 4000 SHRA SCT016CB=
        """;

    private const string EhggTafPayload = """
        ZCZC
        FT150500 EHGG AAA
        TAF AMD EHGG 150739Z 1507/1612 33004KT 9999 BKN007
            TEMPO 1507/1512 7000 SHRA FEW090CB
            BECMG 1509/1512 02010KT CAVOK
            BECMG 1521/1524 34003KT=
        """;

    private const string InvalidIssuedAtTafPayload = """
        ZCZC
        FT150500 EHRD
        TAF EHRD 999999Z 1506/1612 03006KT CAVOK
        """;

    private const string EhleTafPayload = """
        ZCZC
        FT061100 EHLE     LELYSTAD/LELYSTAD   NLD   -3 m.
        TAF EHLE 061119Z 0612/0718 VRB02KT 7000 FEW004 BKN010
            BECMG 0612/0615 4000 BR -DZ SCT002 BKN004
            PROB30 0613/0702 2000 SCT001 BKN002
            PROB40 0702/0711 0800 FG BKN001
            BECMG 0711/0714 5000 BR SCT004 BKN006=
        """;

    private const string EhamTafPayload = """
        ZCZC
        FT061100 EHAM     AMSTERDAM/SCHIPHOL   NLD   -3 m.
        TAF EHAM 061119Z 0612/0718 VRB02KT 7000 FEW004 BKN010
            BECMG 0612/0615 4000 BR -DZ SCT002 BKN004
            PROB30 0613/0702 2000 SCT001 BKN002
            PROB40 0702/0711 0800 FG BKN001
            BECMG 0711/0714 5000 BR SCT004 BKN006=
        """;

    private const string EhrdKnmiTafPayload = """
        ZCZC
        FT061100 EHRD     ROTTERDAM/THE HAGUE AIRPORT   NLD   -5 m.
        TAF EHRD 061119Z 0612/0718 VRB02KT 9999 BKN020
            BECMG 0615/0618 6000 SCT004 BKN010
            BECMG 0621/0624 3000 BR -DZ SCT002 BKN003
            PROB30 0703/0710 0800 BCFG BKN001
            BECMG 0709/0712 6000 NSW SCT003 BKN005
            PROB30 0712/0716 9999 SCT005 BKN020=
        """;

    private const string EhggKnmiTafPayload = """
        ZCZC
        FT061100 EHGG     GRONINGEN/EELDE   NLD   5 m.
        TAF EHGG 061119Z 0612/0718 24004KT 2000 -DZ BKN001
            PROB30 TEMPO 0612/0616 4000 BR BKN003
            BECMG 0616/0619 0800 FG BCFG OVC000
            PROB40 0619/0708 0300 FZFG
            PROB30 0712/0718 2000 BR BKN002=
        """;

    private const string EhbkTafPayload = """
        ZCZC
        FT061100 EHBK     MAASTRICHT/MAASTRICHT-AACHEN   NLD   114 m.
        TAF EHBK 061119Z 0612/0718 05005KT 9000 BKN008
            PROB30 0614/0701 6000 BKN004
            BECMG 0622/0701 6000 BKN004
            PROB40 0701/0708 4000 BR BKN002
            PROB30 0701/0709 0600 FG FZFG OVC000
            BECMG 0709/0712 FEW010 SCT030=
        """;

    private const string EhehTafPayload = """
        ZCZC
        FT061100 EHEH     EINDHOVEN/EINDHOVEN   NLD   22 m.
        TAF EHEH 061159Z 0612/0718 06006KT 9999 BKN008
            PROB40 TEMPO 0612/0621 4000 BR BKN004
            BECMG 0621/0623 2000 -DZ BR SCT003 BKN004
            PROB30 0621/0710 VRB01KT 0600 FG OVC000
            BECMG 0709/0711 6000 NSW SCT005 BKN008
            BECMG 0712/0714 FEW008 SCT018 BKN025=
        """;

    private const string EhgrTafNilPayload = """
        ZCZC
        FC061300 EHGR     GILZE-RIJEN/GILZE-RIJEN   NLD   14 m.
        TAF EHGR 061300Z NIL=
        """;

    private const string EhwoTafNilPayload = """
        ZCZC
        FC061300 EHWO     WOENSDRECHT/WOENSDRECHT   NLD   19 m.
        TAF EHWO 061300Z NIL=
        """;

    private const string EhkdTafPayload = """
        ZCZC
        FC061400 EHKD     DE KOOY/DE KOOY   NLD   1 m.
        TAF EHKD 061356Z 0614/0702 24004KT 1500 -DZRA BR BKN007
            TEMPO 0614/0617 3500 SCT002 OVC003
            PROB30 TEMPO 0614/0617 0700 FG OVC001
            BECMG 0617/0619 6000 NSW FEW015 SCT020 BKN040
            TEMPO 0619/0702 4000 BR
            PROB30 0622/0702 0400 FG VV000=
        """;

    private const string EhlwTafPayload = """
        ZCZC
        FC061400 EHLW     LEEUWARDEN/LEEUWARDEN   NLD   1 m.
        TAF EHLW 061357Z 0614/0702 31004KT 0700 FG OVC001
            BECMG 0614/0616 6000 NSW FEW015 SCT020 BKN040
            BECMG 0616/0618 0400 FG VV000=
        """;

    private const string EhvkTafPayload = """
        ZCZC
        FC061400 EHVK     VOLKEL/VOLKEL   NLD   21 m.
        TAF EHVK 061400Z 0614/0702 07006KT 9999 OVC007
            PROB40 TEMPO 0614/0620 4000 BR BKN004
            BECMG 0620/0622 2000 -DZ BR SCT002 BKN003
            PROB30 TEMPO 0620/0702 0600 FG OVC000=
        """;

    public static IEnumerable<object[]> KnmiRawTafSamples =>
    [
        [EhleTafPayload, "EHLE", 6, 11, 19, 5, 6, 12, 7, 18, false, true, true],
        [EhamTafPayload, "EHAM", 6, 11, 19, 5, 6, 12, 7, 18, false, true, true],
        [EhrdKnmiTafPayload, "EHRD", 6, 11, 19, 6, 6, 12, 7, 18, false, true, false],
        [EhggKnmiTafPayload, "EHGG", 6, 11, 19, 5, 6, 12, 7, 18, false, true, true],
        [EhbkTafPayload, "EHBK", 6, 11, 19, 6, 6, 12, 7, 18, false, true, true],
        [EhehTafPayload, "EHEH", 6, 11, 59, 6, 6, 12, 7, 18, false, true, true],
        [EhgrTafNilPayload, "EHGR", 6, 13, 0, 1, 0, 0, 0, 0, true, false, false],
        [EhwoTafNilPayload, "EHWO", 6, 13, 0, 1, 0, 0, 0, 0, true, false, false],
        [EhkdTafPayload, "EHKD", 6, 13, 56, 6, 6, 14, 7, 2, false, true, false],
        [EhlwTafPayload, "EHLW", 6, 13, 57, 3, 6, 14, 7, 2, false, false, false],
        [EhvkTafPayload, "EHVK", 6, 14, 0, 4, 6, 14, 7, 2, false, true, true]
    ];
}
