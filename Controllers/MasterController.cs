using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.InkML;
using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Wordprocessing;
 
using HCMSys.Models;
 
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading.Tasks;
namespace HCMSys.Controllers
{
    public class MasterController : Controller
    {
    
        private readonly IWebHostEnvironment _env;
        public MasterController(  IWebHostEnvironment env )
        {
     
            _env = env;
 
        } 
        /// <summary>
        /// ////Project master
        /// </summary>
        /// <returns></returns>
        public ActionResult ProjectIndex()
        {

            return View();
        }
        
       
        private class WebClient : System.Net.WebClient
        {
            public int Timeout { get; set; }

            protected override WebRequest GetWebRequest(Uri uri)
            {
                WebRequest lWebRequest = base.GetWebRequest(uri);
                lWebRequest.Timeout = Timeout;
                ((HttpWebRequest)lWebRequest).ReadWriteTimeout = Timeout;
                return lWebRequest;
            }
        }
        public ActionResult ProfileIndex()
        {
            return View();
        }
        public ActionResult Profile()
        {
            return View();
        }

        public ActionResult Role()
        {
            return View();
        }

        public ActionResult UserIndex()
        {
            return View();
        }
        public ActionResult User()
        {
            return View();
        }

        public ActionResult AccountIndex()
        {
            return View();
        }
        public ActionResult Account()
        {
            return View();
        }
        public ActionResult ApprovalIndex()
        {
            return View();
        }
        public ActionResult Approval()
        {
            return View();
        }
        public ActionResult ProductsServices()
        {
            return View();
        }
        public ActionResult ProductsServicesIndex()
        {
            return View();
        }
        public ActionResult Calendar()
        {
            return View();
        }
        public ActionResult PatternDefinitionIndex()
        {
            return View();
        }
        public ActionResult PatternDefinition()
        {
            return View();
        }
        public ActionResult PatternAssignmentIndex()
        {
            return View();
        }
        public ActionResult PatternAssignment(string? id = null)
        {
            ViewBag.AssignmentId = id ?? "";
            return View();
        }
        public ActionResult ClientContractIndex()
        {
            return View();
        }
        public ActionResult ClientContract()
        {
            return View();
        }
        public ActionResult GrievancesIndex()
        {
            return View();
        }
        public ActionResult Grievances()
        {
            return View();
        }
        public ActionResult DisciplinaryActionIndex()
        {
            return View();
        }
        public ActionResult DisciplinaryAction()
        {
            return View();
        }
        public ActionResult Sectors()
        {
            return View();
        }
        public ActionResult AttachmentGridTest()
        {
            return View();
        }
    }
}
