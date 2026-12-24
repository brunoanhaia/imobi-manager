# Changelog

## [0.2.0](https://github.com/brunoanhaia/imobi-manager/compare/imobi-manager-v0.1.0...imobi-manager-v0.2.0) (2026-12-24)


### Features

* **api:** contratos da API e serviços de cadastro ([5819018](https://github.com/brunoanhaia/imobi-manager/commit/58190183a29c2b2241eabf2b3d6a6f8a2c9e9273))
* **api:** infraestrutura comum — auth JWT, storage e tratamento de erros ([6e51dbb](https://github.com/brunoanhaia/imobi-manager/commit/6e51dbb2b443e25d142da48a4dedcd410171dd46))
* **api:** migration inicial do EF Core + registro dos geradores de PDF ([7780ace](https://github.com/brunoanhaia/imobi-manager/commit/7780ace7f84b9ba632c81c9d4f51ad4b92ce962b))
* **api:** modelo de domínio e persistência com EF Core ([1ca4413](https://github.com/brunoanhaia/imobi-manager/commit/1ca44132dcae257ffe238597351f98d26e965ba1))
* **api:** núcleo de locação — contratos, financeiro e dashboard ([a20b6ea](https://github.com/brunoanhaia/imobi-manager/commit/a20b6eaf5f79876cdc44b5942b3659285463711b))
* **api:** pipeline HTTP, PDF, jobs e seed — backend completo compilando ([26c42bc](https://github.com/brunoanhaia/imobi-manager/commit/26c42bc8e07ef05a040930ca72950851e115bf0d))
* **b1+b2+b8:** informe de rendimentos, cobranças simuladas e abstração OCR ([480df1f](https://github.com/brunoanhaia/imobi-manager/commit/480df1f1890aacf78f8707a6dbcef8481965b674))
* **b3+b6:** prestação de contas ao proprietário e inadimplência ativa ([370be95](https://github.com/brunoanhaia/imobi-manager/commit/370be957c45354848228575add56da998d12df47))
* **b4:** notificações por e-mail de vencimento e atraso ([10e813c](https://github.com/brunoanhaia/imobi-manager/commit/10e813cfde0fd84c7240781958de0efd8e92065e))
* **b5:** vistorias de entrada/saída com laudo em PDF ([fa94ca6](https://github.com/brunoanhaia/imobi-manager/commit/fa94ca61a174a469ce38fcfa6877a6f80103a5b8))
* **b7:** índice IPCA automático via IBGE com degradação graciosa ([b828ce6](https://github.com/brunoanhaia/imobi-manager/commit/b828ce68989bdec76be1c92e0228977b737a06ab))
* **fase2:** portais (VRSync), API pública v1 e pipeline de leads ([454177c](https://github.com/brunoanhaia/imobi-manager/commit/454177cc15e52db4125dce194892d5e2a0ef261e))
* **fase3:** site público Next.js — home, busca, ficha e formulário de lead ([6881ed6](https://github.com/brunoanhaia/imobi-manager/commit/6881ed6fa8ed79dc85083c47c34ec41a79317736))
* **mobile:** site mobile-first e painel para tarefas de campo ([5cb7634](https://github.com/brunoanhaia/imobi-manager/commit/5cb763437456b4bbc963e784dbf152709280c2d3))
* **venda:** imóveis para alugar e vender — finalidade de ponta a ponta ([00aded8](https://github.com/brunoanhaia/imobi-manager/commit/00aded83d2c2f482107a90feba9cf0261125d7cb))
* **web:** painel de gestão — React + Vite + TypeScript + Ant Design ([3b5b9b3](https://github.com/brunoanhaia/imobi-manager/commit/3b5b9b3cdc7f3e960adb8465dbe7d14c6598b1ad))


### Bug Fixes

* **api:** align EF Core and Relational packages to 10.0.16 ([#89](https://github.com/brunoanhaia/imobi-manager/issues/89)) ([409f3b3](https://github.com/brunoanhaia/imobi-manager/commit/409f3b362454a1b9fe84e54279ae7f08d859901e))
* **api:** código interno na cláusula DO OBJETO e CNPJ válido no seed ([293db99](https://github.com/brunoanhaia/imobi-manager/commit/293db99206ce438a466a68eed8b75bd7f6c6402b))
* **api:** prorata die nas mensalidades e recibo do proprietário ([38fbb0b](https://github.com/brunoanhaia/imobi-manager/commit/38fbb0bc223d223197e16ca6d3f0b09a8c65c6e8))
* **api:** restrict photo delete and vistoria/document reads to Admin/Corretor ([#14](https://github.com/brunoanhaia/imobi-manager/issues/14)) ([#75](https://github.com/brunoanhaia/imobi-manager/issues/75)) ([83ef6ec](https://github.com/brunoanhaia/imobi-manager/commit/83ef6ecd798286cdbd72c7c18adca6b9d2437051))
* auth identity, combined roles and financial composition ([#11](https://github.com/brunoanhaia/imobi-manager/issues/11), [#12](https://github.com/brunoanhaia/imobi-manager/issues/12), [#13](https://github.com/brunoanhaia/imobi-manager/issues/13)) ([#70](https://github.com/brunoanhaia/imobi-manager/issues/70)) ([b5143f3](https://github.com/brunoanhaia/imobi-manager/commit/b5143f3e839b2a23750003d8f6fe598c51522c27))
* **seguranca:** segredos fora do repositório, tudo via variáveis de ambiente ([531bb08](https://github.com/brunoanhaia/imobi-manager/commit/531bb08f10b23c5c20c241cbb37773f4232110cb))
* **storage:** harden LocalDiskStorage path traversal guard ([#20](https://github.com/brunoanhaia/imobi-manager/issues/20)) ([#71](https://github.com/brunoanhaia/imobi-manager/issues/71)) ([1f2fb53](https://github.com/brunoanhaia/imobi-manager/commit/1f2fb5378dbf67e5e38eda66640eb5cc0f93f370))
* **users:** reject arbitrary roles and guard the last active admin ([#17](https://github.com/brunoanhaia/imobi-manager/issues/17)) ([#73](https://github.com/brunoanhaia/imobi-manager/issues/73)) ([7fe524c](https://github.com/brunoanhaia/imobi-manager/commit/7fe524c302c66806ee125b32341cc1fd34b59d9a))
