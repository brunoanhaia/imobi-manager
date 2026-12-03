namespace ImobiManager.Api.Common;

/// <summary>Validação de CPF/CNPJ e formatação de documentos brasileiros.</summary>
public static class DocsValidation
{
    public static bool CpfValido(string cpf)
    {
        cpf = new string(cpf.Where(char.IsDigit).ToArray());
        if (cpf.Length != 11 || cpf.Distinct().Count() == 1) return false;

        int soma = 0;
        for (int i = 0; i < 9; i++) soma += (cpf[i] - '0') * (10 - i);
        int resto = soma % 11;
        int dv1 = resto < 2 ? 0 : 11 - resto;
        if (dv1 != cpf[9] - '0') return false;

        soma = 0;
        for (int i = 0; i < 10; i++) soma += (cpf[i] - '0') * (11 - i);
        resto = soma % 11;
        int dv2 = resto < 2 ? 0 : 11 - resto;
        return dv2 == cpf[10] - '0';
    }

    public static bool CnpjValido(string cnpj)
    {
        cnpj = new string(cnpj.Where(char.IsDigit).ToArray());
        if (cnpj.Length != 14 || cnpj.Distinct().Count() == 1) return false;

        int[] pesos1 = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        int soma = 0;
        for (int i = 0; i < 12; i++) soma += (cnpj[i] - '0') * pesos1[i];
        int dv1 = soma % 11 < 2 ? 0 : 11 - soma % 11;
        if (dv1 != cnpj[12] - '0') return false;

        int[] pesos2 = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        soma = 0;
        for (int i = 0; i < 13; i++) soma += (cnpj[i] - '0') * pesos2[i];
        int dv2 = soma % 11 < 2 ? 0 : 11 - soma % 11;
        return dv2 == cnpj[13] - '0';
    }

    public static string SomenteDigitos(string valor) => new(valor.Where(char.IsDigit).ToArray());
}
