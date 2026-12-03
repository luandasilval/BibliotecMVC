using System.Security.Claims;
using BibliotecMVC.Data;
using BibliotecMVC.Models;
using BibliotecMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BibliotecMVC.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuarioController : Controller
{
    private readonly AppDbContext _context;

    //permite acessar as informaçoes do ambiente da aplicalção
    private readonly IWebHostEnvironment _environment;

    private readonly IPasswordHasher<Usuario> _passwordHasher;

    public UsuarioController(AppDbContext context, IWebHostEnvironment environment, IPasswordHasher<Usuario> passwordHasher)
    {
        _context = context;
        _environment = environment;
        _passwordHasher = passwordHasher;
    }

    //Carrega os cursos cadastrados no banco de dados 
    //o viewbag utiliza tipagem dinamica, permitindo criar e acessar as propriedades sem precisar realizar uma conversao de tipo explicita 
    private async Task CarregarCursos()
    {
        ViewBag.Cursos = await _context.Curso
        .OrderBy(c => c.Nome)
        .ToListAsync();
    }
    [HttpGet]
    public async Task<IActionResult> Cadastrar()
    {
        //carrega os cursos cadastrados no banco de dados para exibir na view
        await CarregarCursos();
        return View(new CadastrarUsuarioViewModel());
        //por boas praticas é legal retornar a view model para garantir que o model seja inicializado
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(CadastrarUsuarioViewModel model)
    {
        if (model.TipoUsuario != "Aluno" && model.TipoUsuario != "Administrador")
        {
            ModelState.AddModelError("TipoUsuario", "Tipo de usuário inválido.");
        }
        bool emailExiste = await _context.Usuario.AnyAsync(u => u.Email == model.Email);

        if (emailExiste)
        {
            ModelState.AddModelError("Email", "O email já está em uso.");
        }

        if (!ModelState.IsValid)
        {
            await CarregarCursos();
            return View(model);
        }

        //* validando campos especificos de alunos
        if (model.TipoUsuario == "Aluno")
        {
            //valida se o campo esta vazio ou em branco 
            if (string.IsNullOrWhiteSpace(model.Matricula))
            {
                ModelState.AddModelError("Matricula", "Informe a matrícula do aluno.");
            }
            else
            {
                bool matriculaExiste = await _context.Aluno.AnyAsync(a => a.Matricula == model.Matricula);
                if (matriculaExiste)
                {
                    ModelState.AddModelError("Matricula", "Esta matrícula já está em uso.");
                }
            }
            if (!model.DataNascimento.HasValue)
            {
                ModelState.AddModelError("DataNascimento", "Informe a data de nascimento do aluno.");
            }
            //valida se a data de nascimento é futura
            else if (model.DataNascimento.Value > DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida.");
            }

            bool cursoExiste = await _context.Curso.AnyAsync(c => c.IdCurso == model.IdCurso);
            if (!cursoExiste)
            {
                ModelState.AddModelError("IdCurso", "Selecione um curso válido.");
            }
        }

        //Valida os campos especificos do admiistrador
        if (model.TipoUsuario == "Administrador")
        {
            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF do administrador.");
            }
            else
            {
                bool nifExiste = await _context.Administrador.AnyAsync(a => a.NIF == model.NIF);
                if (nifExiste)
                {
                    ModelState.AddModelError("NIF", "Este NIF já está em uso.");
                }
            }
        }

        //verificar a extensao da imagem
        if (model.Foto != null)
        {
            //obte a extensao do arquivo e converte para minusculo
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            string[] extensoesPermitidas = { ".jpg", ".jpeg", ".png" };
            if (!extensoesPermitidas.Contains(extensao))
            {
                ModelState.AddModelError("Foto", "Formato de imagem inválido. Apenas JPG, JPEG e PNG são permitidos.");
            }
        }
        //verifica se temos erro de validação
        if (!ModelState.IsValid)
        {
            //temos que carregar os cursos novamente, pois o viewbag nao ,amtem os dados entre as requisições
            //para preencher o select novamente, precisamos carregar os cursos novamente
            await CarregarCursos();
            return View(model);
        }

        //cria um novo usuario
        Usuario usuario = new Usuario
        {
            Nome = model.Nome,
            Email = model.Email,
            DataCadastro = DateTime.Now,
            Excluido = false,
        };

        //gera o hash da senha 
        usuario.Senha = _passwordHasher.HashPassword(usuario, model.Senha);

        //verifica se uma foto for enviada
        if (model.Foto != null)
        {
            //define a pasta onde as fotos serao armazenadas
            //retorna o caminho fisico da pasta wwwroot
            //  "imgs", "usuarios" sao as subpastas onde as imagens serao armazenadas
            var pasta = Path.Combine(_environment.WebRootPath, "imgs", "usuarios");

            //cria a pasta caso ela nao exista
            Directory.CreateDirectory(pasta);

            //oobtem a extensao da imagem (que ja validamos anteriormente)
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            //gera um unico nome para imagem 
            var nomeArquivo = Guid.NewGuid().ToString() + extensao;

            //monta o caminh completo do arquivo
            var caminho = Path.Combine(pasta, nomeArquivo);

            //salva a imagem
            // fileStream: classe utilizada para realizar operações de escrita e leitura de arquivos
            // fileMode.Create: cria um novo arquivo ou sobrescreve um arquivo existente
            using (var stream = new FileStream(caminho, FileMode.Create))
            {
                // CopyToAsync: copia o conteudo da foto enviada para o arquivo
                await model.Foto.CopyToAsync(stream);
            }
            usuario.CaminhoFoto = "imgs/usuarios/" + nomeArquivo;
        }
        //add o usuario no contexto do banco de dados
        _context.Usuario.Add(usuario);

        if (model.TipoUsuario == "Aluno")
        {
            Aluno aluno = new Aluno
            {
                IdAlunoNavigation = usuario,
                Matricula = model.Matricula!,
                Celular = model.Celular,
                DataNascimento = model.DataNascimento!.Value,
                IdCurso = model.IdCurso!.Value,
                EmailVerificado = false
            };
            _context.Aluno.Add(aluno);
        }
        //cria um registroe especifico do adm
        if (model.TipoUsuario == "Administrador")
        {
            Administrador administrador = new Administrador
            {
                IdAdministradorNavigation = usuario,
                NIF = model.NIF!,
                NivelAcesso = 1
            };
            _context.Administrador.Add(administrador);
        }

        //salva as alterações no banco de dados
        await _context.SaveChangesAsync();

        TempData["Sucesso"] = "Usuário cadastrado com sucesso!";
        return RedirectToAction("Index");
    }
    [HttpGet]
    public async Task<IActionResult> Index(string? busca, int? idCurso, string? tipoUsuario, bool? excluido)
    {
        var consulta = _context.Usuario
        //Carrega os dados do curso associado ao aluno 
        //Include: Carrega um relacionamento ditero da entidade principal
            .Include(u => u.Aluno)
                //theninclude: Carrega um relacionamento indireto da entidade principal(aluno)
                .ThenInclude(a => a.IdCursoNavigation)
            .Include(u => u.Administrador)
            //asqueryable: permite que a consulta seja construída antes de executa-la
            //possibilita adicionar filtros, ordenações e outras condições antes da busca no banco de dados
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            consulta = consulta.Where(u =>
            u.Nome.Contains(busca) ||
            u.Email.Contains(busca) ||
            (u.Aluno != null &&
              u.Aluno.IdCursoNavigation.Nome.Contains(busca))
            );
        }

        if (idCurso.HasValue)
        {
            consulta = consulta.Where(u =>
            u.Aluno != null &&
            u.Aluno.IdCurso == idCurso.Value);
        }

        if (tipoUsuario == "Aluno")
        {
            consulta = consulta.Where(u => u.Aluno != null);
        }
        else if (tipoUsuario == "Administrador")
        {
            consulta = consulta.Where(u => u.Administrador != null);
        }

        //filtra pelo status do usuario
        if (excluido.HasValue)
        {
            consulta = consulta.Where(u => u.Excluido == excluido.Value);
        }

        //carrega os cursos para exibir no filtro
        await CarregarCursos();

        //mantem os valores preenchidos nos campos de busca e filtros
        ViewBag.Busca = busca;
        ViewBag.IdCurso = idCurso;
        ViewBag.TipoUsuario = tipoUsuario;
        ViewBag.Excluido = excluido;

        //executa a consulta e ordena os usuarios pelo nome
        var usuarios = await consulta
        .OrderBy(u => u.Nome)
        .ToListAsync();

        //retorna a visualização da index lista de usuarios com os usuarios rncontrados (com filtro ou sem filtro)
        return View(usuarios);
    }

    //soft delete
    [HttpPost]
    public async Task<IActionResult> Excluir(int id)
    {
        //obtem o id do usuario logado
        var idUsuarioLogado = User.FindFirstValue(ClaimTypes.NameIdentifier);

        //impede que o adm exclua a propria conta
        if (idUsuarioLogado == id.ToString())
        {
            TempData["Erro"] = "Você não pode excluir seu próprio usuário.";
            return RedirectToAction("Index");
        }
        //busca o usuario no banco de dados pelo id
        var usuario = await _context.Usuario.FirstOrDefaultAsync(u => u.IdUsuario == id);

        //verifica se o usuario existe
        if (usuario == null)
        {
            return NotFound();
        }
        //realiza a exclusao logica do usuario
        usuario.Excluido = true;

        //salva as alterações no banco de dados
        await _context.SaveChangesAsync();

        //define mensagem de sucesso
        TempData["Sucesso"] = "Usuário excluído com sucesso!";
        return RedirectToAction("Index");
    }

}