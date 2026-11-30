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
            else if (model.DataNascimento.Value>DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError("DataNascimento", "Data de nascimento inválida.");
            }
        }
    }
}