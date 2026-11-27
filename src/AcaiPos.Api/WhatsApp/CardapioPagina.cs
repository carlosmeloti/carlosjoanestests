namespace AcaiPos.Api.WhatsApp;

public static class CardapioPagina
{
    public static string Html(Guid lojaId)
        => $$"""
        <!DOCTYPE html>
        <html lang="pt-BR">
        <head>
        <meta charset="utf-8"/>
        <meta name="viewport" content="width=device-width, initial-scale=1"/>
        <title>Cardápio</title>
        <style>
        body{font-family:Segoe UI,sans-serif;margin:0;background:#f6f3ee;color:#241c16}
        main{max-width:720px;margin:0 auto;padding:24px}
        h1{font-size:28px;margin:0 0 8px}
        button,input,select,textarea{font:inherit}
        .item{background:#fff;border-radius:12px;padding:12px 16px;margin:8px 0;display:flex;justify-content:space-between;gap:12px;align-items:center}
        button{background:#7a3e12;color:#fff;border:0;border-radius:10px;padding:10px 14px;cursor:pointer}
        .linha{display:flex;gap:8px;margin:8px 0}
        input,select,textarea{width:100%;padding:10px;border:1px solid #d9cfc3;border-radius:10px;box-sizing:border-box}
        .oculto{display:none}
        img{width:220px;height:220px}
        </style>
        </head>
        <body>
        <main>
        <h1 id="loja">Cardápio</h1>
        <section id="lista"></section>
        <section id="pedido" class="oculto">
          <h2>Seu pedido</h2>
          <div id="cesta"></div>
          <label>Entrega ou retirada</label>
          <select id="tipo"><option value="Retirada">Retirada</option><option value="Entrega">Entrega</option></select>
          <label>Endereço</label>
          <input id="endereco" placeholder="Rua, número, bairro"/>
          <label>Forma pretendida</label>
          <select id="forma"></select>
          <div id="hora" class="oculto">
            <label>PIX</label>
            <select id="momento"><option value="Agora">PIX agora</option><option value="NoAto">PIX no ato</option></select>
          </div>
          <label>Nome</label>
          <input id="nome"/>
          <label>Telefone</label>
          <input id="telefone"/>
          <label>Observação do pedido</label>
          <textarea id="obs" rows="2"></textarea>
          <button id="enviar" type="button">Confirmar pedido</button>
        </section>
        <section id="resultado" class="oculto">
          <h2 id="numero"></h2>
          <p id="aviso"></p>
          <img id="qr" alt="QR do PIX" class="oculto"/>
          <p id="cola"></p>
          <button id="deNovo" type="button" class="oculto">Gerar outro PIX</button>
        </section>
        </main>
        <script>
        const lojaId = "{{lojaId}}";
        const params = new URLSearchParams(location.search);
        const wa = params.get("wa") || "";
        const cesta = [];
        let formas = [];
        let pedido = null;
        const moeda = new Intl.NumberFormat("pt-BR", {style:"currency", currency:"BRL"});
        async function carregar(){
          const resposta = await fetch(`/cardapio/${lojaId}/dados${wa ? "?wa=" + encodeURIComponent(wa) : ""}`);
          const dados = await resposta.json();
          document.getElementById("loja").textContent = dados.loja || "Cardápio";
          if (dados.telefone) document.getElementById("telefone").value = dados.telefone;
          formas = dados.formas || [];
          const select = document.getElementById("forma");
          formas.forEach(forma => {
            const opcao = document.createElement("option");
            opcao.value = forma.id;
            opcao.textContent = forma.descricao;
            select.appendChild(opcao);
          });
          select.onchange = mostrarHora;
          mostrarHora();
          const lista = document.getElementById("lista");
          (dados.categorias || []).forEach(categoria => {
            const titulo = document.createElement("h2");
            titulo.textContent = categoria.nome;
            lista.appendChild(titulo);
            (dados.produtos || []).filter(p => (p.categorias || []).includes(categoria.id)).forEach(produto => {
              const linha = document.createElement("div");
              linha.className = "item";
              const nome = document.createElement("div");
              nome.textContent = produto.nome + " · " + moeda.format(produto.preco);
              const botao = document.createElement("button");
              botao.type = "button";
              botao.textContent = "Adicionar";
              botao.onclick = () => adicionar(produto);
              linha.append(nome, botao);
              lista.appendChild(linha);
            });
          });
        }
        function mostrarHora(){
          const forma = formas.find(item => item.id === document.getElementById("forma").value);
          document.getElementById("hora").className = forma && forma.pix ? "" : "oculto";
        }
        function adicionar(produto){
          const obs = prompt("Adicional? Deixe vazio se não tiver.", "") || "";
          cesta.push({productId: produto.id, quantity: 1, observacao: obs, nome: produto.nome, preco: produto.preco});
          desenhar();
        }
        function desenhar(){
          const alvo = document.getElementById("cesta");
          alvo.innerHTML = "";
          cesta.forEach(item => {
            const linha = document.createElement("div");
            linha.textContent = item.quantity + " × " + item.nome + (item.observacao ? " (" + item.observacao + ")" : "");
            alvo.appendChild(linha);
          });
          document.getElementById("pedido").className = cesta.length ? "" : "oculto";
        }
        document.getElementById("enviar").onclick = async () => {
          const corpo = {
            idExterno: crypto.randomUUID().replace(/-/g, ""),
            nome: document.getElementById("nome").value,
            telefone: document.getElementById("telefone").value,
            endereco: document.getElementById("endereco").value,
            observacao: document.getElementById("obs").value,
            tipoEntrega: document.getElementById("tipo").value,
            formaPagamentoId: document.getElementById("forma").value,
            momentoPix: document.getElementById("momento").value,
            waToken: wa,
            itens: cesta.map(item => ({productId: item.productId, quantity: item.quantity, observacao: item.observacao}))
          };
          const resposta = await fetch(`/cardapio/${lojaId}/pedidos`, {method:"POST", headers:{"Content-Type":"application/json"}, body: JSON.stringify(corpo)});
          const json = await resposta.json();
          if (!resposta.ok){ alert(json.mensagem || "Não foi possível gravar."); return; }
          pedido = json;
          mostrar(json);
        };
        function mostrar(json){
          document.getElementById("lista").className = "oculto";
          document.getElementById("pedido").className = "oculto";
          document.getElementById("resultado").className = "";
          document.getElementById("numero").textContent = "Pedido " + json.numero;
          const qr = document.getElementById("qr");
          const cola = document.getElementById("cola");
          const aviso = document.getElementById("aviso");
          const deNovo = document.getElementById("deNovo");
          if (json.copiaECola){
            aviso.textContent = "Pague o PIX. O pedido já foi para a loja.";
            qr.src = `/cardapio/pedido/${json.id}/qr?t=${encodeURIComponent(json.token)}`;
            qr.className = "";
            cola.textContent = json.copiaECola;
            deNovo.className = "oculto";
            acompanhar(json);
          } else if (json.momento === "NoAto"){
            aviso.textContent = "O QR chega quando o pedido estiver pronto para retirar ou a caminho.";
            qr.className = "oculto";
            cola.textContent = "";
          } else if (json.cobranca === "Expirado"){
            aviso.textContent = "O PIX expirou. O pedido continua na loja.";
            deNovo.className = "";
          } else {
            aviso.textContent = "A loja recebeu a forma pretendida: " + (json.forma || "");
            qr.className = "oculto";
          }
        }
        async function acompanhar(json){
          const resposta = await fetch(`/cardapio/pedido/${json.id}?t=${encodeURIComponent(json.token)}`);
          if (!resposta.ok) return;
          const atual = await resposta.json();
          if (atual.cobranca === "Recebido"){
            document.getElementById("aviso").textContent = "PIX recebido.";
            document.getElementById("qr").className = "oculto";
            return;
          }
          if (atual.cobranca === "Expirado"){
            document.getElementById("aviso").textContent = "O PIX expirou. O pedido continua na loja.";
            document.getElementById("qr").className = "oculto";
            document.getElementById("deNovo").className = "";
            return;
          }
          setTimeout(() => acompanhar(json), 3000);
        }
        document.getElementById("deNovo").onclick = async () => {
          if (!pedido) return;
          const resposta = await fetch(`/cardapio/pedido/${pedido.id}/cobranca?t=${encodeURIComponent(pedido.token)}`, {method:"POST"});
          const json = await resposta.json();
          if (!resposta.ok){ alert(json.mensagem || "Não foi possível gerar o PIX."); return; }
          pedido = json;
          mostrar(json);
        };
        carregar();
        </script>
        </body>
        </html>
        """;
}
