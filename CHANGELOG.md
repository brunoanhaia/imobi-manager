# Changelog

## [0.3.1](https://github.com/orih-labs/imobi-manager/compare/imobi-manager-v0.3.0...imobi-manager-v0.3.1) (2026-12-26)


### Bug Fixes

* **api:** harden storage, validation and state transitions ([#19](https://github.com/orih-labs/imobi-manager/issues/19), [#26](https://github.com/orih-labs/imobi-manager/issues/26), [#39](https://github.com/orih-labs/imobi-manager/issues/39), [#40](https://github.com/orih-labs/imobi-manager/issues/40), [#41](https://github.com/orih-labs/imobi-manager/issues/41), [#43](https://github.com/orih-labs/imobi-manager/issues/43)) ([#98](https://github.com/orih-labs/imobi-manager/issues/98)) ([2e2781d](https://github.com/orih-labs/imobi-manager/commit/2e2781d34914c54c5f1f71e2a07f58f3be00b8b3))

## [0.3.0](https://github.com/brunoanhaia/imobi-manager/compare/imobi-manager-v0.2.2...imobi-manager-v0.3.0) (2026-12-26)


### Features

* **docker:** Docker packaging, production compose, and GHCR release workflow ([#97](https://github.com/brunoanhaia/imobi-manager/issues/97)) ([645963f](https://github.com/brunoanhaia/imobi-manager/commit/645963f1b43efc810784c1014080cd0cf5465a34))


### Bug Fixes

* **site:** harden public site API errors, validation and SEO ([#50](https://github.com/brunoanhaia/imobi-manager/issues/50)) ([#95](https://github.com/brunoanhaia/imobi-manager/issues/95)) ([3b554a2](https://github.com/brunoanhaia/imobi-manager/commit/3b554a2662bc09ad25115261b7ee1ca01b073753))

## [0.2.2](https://github.com/brunoanhaia/imobi-manager/compare/imobi-manager-v0.2.1...imobi-manager-v0.2.2) (2026-12-25)


### Bug Fixes

* **api:** address review findings on indices and term math ([87a4347](https://github.com/brunoanhaia/imobi-manager/commit/87a43479f811556371cfa451e4cb08707d41d794))
* **api:** contract lifecycle, billing and dashboard aggregation ([#23](https://github.com/brunoanhaia/imobi-manager/issues/23), [#24](https://github.com/brunoanhaia/imobi-manager/issues/24), [#38](https://github.com/brunoanhaia/imobi-manager/issues/38)) ([#94](https://github.com/brunoanhaia/imobi-manager/issues/94)) ([a41afe2](https://github.com/brunoanhaia/imobi-manager/commit/a41afe24861819e05345975f45f0c84ad8273e3d))
* **api:** correct money math and contract formatting ([cd99a94](https://github.com/brunoanhaia/imobi-manager/commit/cd99a94ae2bf30da2ddbf1d51d4ec75fb56b2f89))
* **api:** restore zero mora contract and atomic in-flight cleanup ([962052b](https://github.com/brunoanhaia/imobi-manager/commit/962052b8526d81cc4747e6805bf1b103debe401c))
* share IPCA fetch failures and align term labels ([27eacf4](https://github.com/brunoanhaia/imobi-manager/commit/27eacf49b11d0458ae43596a0bcc31d67bf73b5e))
* singularize one-month term and cover redirect rejection ([25bc3b7](https://github.com/brunoanhaia/imobi-manager/commit/25bc3b7f0af69b07bebbec99e3672f65af6ee3b5))

## [0.2.1](https://github.com/brunoanhaia/imobi-manager/compare/imobi-manager-v0.2.0...imobi-manager-v0.2.1) (2026-12-25)


### Bug Fixes

* **api,ci:** close login throttle race and scope secret placeholder filter ([#16](https://github.com/brunoanhaia/imobi-manager/issues/16)) ([3bf13bd](https://github.com/brunoanhaia/imobi-manager/commit/3bf13bdda242725e9e4cd6df18f888d6d1ed7ddc))
* **api,site:** scope public API tokens, constant-time compare and redact lead response ([#15](https://github.com/brunoanhaia/imobi-manager/issues/15)) ([#74](https://github.com/brunoanhaia/imobi-manager/issues/74)) ([09e59d6](https://github.com/brunoanhaia/imobi-manager/commit/09e59d6de190ed8831f0c4c44cf6a05e5ef7e911))
* **api,web:** apply CodeRabbit review findings ([#16](https://github.com/brunoanhaia/imobi-manager/issues/16)) ([0436908](https://github.com/brunoanhaia/imobi-manager/commit/04369088d2a03ffd86be1ebdbc996fe7d61f1136))
* **api,web:** apply PR [#79](https://github.com/brunoanhaia/imobi-manager/issues/79) review findings ([#16](https://github.com/brunoanhaia/imobi-manager/issues/16)) ([bba047d](https://github.com/brunoanhaia/imobi-manager/commit/bba047d5860c048f4766e1c9be5b0e9361fffd61))
* **api:** address CodeRabbit security review findings ([0f851c7](https://github.com/brunoanhaia/imobi-manager/commit/0f851c75816e260eb7598d980dc4bf41dd903a2f))
* **api:** address QA review findings ([f7ce9e6](https://github.com/brunoanhaia/imobi-manager/commit/f7ce9e6186ad45f860a0a4b79c0ccd4a3163e818))
* **api:** address security review findings ([b8255da](https://github.com/brunoanhaia/imobi-manager/commit/b8255da30d276a0a47add6b3082c4113b7d299a1))
* **api:** align rebased tests with password policy ([400ff85](https://github.com/brunoanhaia/imobi-manager/commit/400ff8569b4e4f8bcd1342d0842c5a0bb3f50794))
* **api:** bound login throttle memory ([384b872](https://github.com/brunoanhaia/imobi-manager/commit/384b8727ee3984db2ea7523e93a11fa034dec81f))
* **api:** default blank Bootstrap/Seed admin name and email values ([5360ef3](https://github.com/brunoanhaia/imobi-manager/commit/5360ef33110d3d82edaa8235755b6df82577af30))
* **api:** harden HTTP security and request validation ([#28](https://github.com/brunoanhaia/imobi-manager/issues/28)-[#34](https://github.com/brunoanhaia/imobi-manager/issues/34), [#51](https://github.com/brunoanhaia/imobi-manager/issues/51)) ([30d0201](https://github.com/brunoanhaia/imobi-manager/commit/30d02012103baeba531150c2915c23071ed174c1))
* **api:** scope login lockout to account and client IP ([04f42e9](https://github.com/brunoanhaia/imobi-manager/commit/04f42e9e18b2f9a8eaf7a2c5722085e2db213500))
* **api:** tighten login throttling and notification claims ([dff119a](https://github.com/brunoanhaia/imobi-manager/commit/dff119a35aba9e96695054caf36191d3448ff9cf))
* **api:** validate the store before migrating and normalize the bootstrapped admin email ([3f76e9c](https://github.com/brunoanhaia/imobi-manager/commit/3f76e9cc8976dbbec78ee4d5fa7ff2effbd8c325))
* **auth:** revoke issued JWTs on deactivation, role and password changes ([cb21ca7](https://github.com/brunoanhaia/imobi-manager/commit/cb21ca7241c8dd3bf9ea08fe42e3f63093c6d91c))
* **dev:** default API script to Development on port 5080 ([ed02020](https://github.com/brunoanhaia/imobi-manager/commit/ed020200661bc7421298f410cdd4ba4b25e2827e))
* **dev:** export API_TOKEN from dev-site script ([b211047](https://github.com/brunoanhaia/imobi-manager/commit/b211047e58977072cd380a8767a23ea110cda2ff))
* **infra:** restrict demo seed to dev/testing and bind dev services to loopback ([#35](https://github.com/brunoanhaia/imobi-manager/issues/35)) ([14234f5](https://github.com/brunoanhaia/imobi-manager/commit/14234f5e2fb228cfbdb4d26f4b8384b0a642ccb9))
* **uploads:** validate magic bytes, strip image metadata and send nosniff ([#18](https://github.com/brunoanhaia/imobi-manager/issues/18)) ([#76](https://github.com/brunoanhaia/imobi-manager/issues/76)) ([896c7cb](https://github.com/brunoanhaia/imobi-manager/commit/896c7cbcad6ed79d6213ca7df77282e6bfaf66dd))
* **web,api:** harden session validation and document JWT revocation ([#16](https://github.com/brunoanhaia/imobi-manager/issues/16)) ([d7a6809](https://github.com/brunoanhaia/imobi-manager/commit/d7a6809156cc73835605b13a4416735fabbde4fd))
* **web:** ignore headerless 401 for a newer stored session ([#16](https://github.com/brunoanhaia/imobi-manager/issues/16)) ([614b782](https://github.com/brunoanhaia/imobi-manager/commit/614b782cc39c6242cd5d5da83bc4e68eea288fc3))
* **web:** validate session on boot and clear query cache on logout ([a00ef27](https://github.com/brunoanhaia/imobi-manager/commit/a00ef2793fb267e3b9afc5352def21789684ed30))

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
