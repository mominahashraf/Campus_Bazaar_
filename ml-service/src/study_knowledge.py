"""Small, explicitly labelled offline reference for common university concepts.
No external model, inference, or fabricated citations.
"""
import re
from sklearn.feature_extraction.text import ENGLISH_STOP_WORDS

# title, direct definition, key points, example, aliases
TOPICS = [
("Data Science", "Data Science (DS) is the interdisciplinary field of extracting useful insights from data through statistics, programming, and domain knowledge.", ["Collect and clean data.", "Explore patterns and visualize findings.", "Build and evaluate statistical or machine-learning models.", "Communicate insights to support decisions."], "Predicting student performance from study hours and attendance is a data-science task. In a DSA context, DS may also mean data structures.", ["data science","ds"]),
("Data Structures and Algorithms (DSA)", "DSA is the study of organizing data efficiently and designing step-by-step procedures to solve problems.", ["Data structures: arrays, linked lists, stacks, queues, trees, graphs, and hash tables.", "Algorithms: searching, sorting, traversal, and optimization.", "Efficiency is measured using time and space complexity."], "Binary search finds a target in a sorted array in O(log n) time; linear search takes O(n).", ["dsa","data structures and algorithms","data structure and algorithm"]),
("Data structures", "A data structure is a way to organize and store data so that operations such as access, insertion, deletion, and searching can be performed efficiently.", ["Linear structures: arrays, linked lists, stacks, queues.", "Nonlinear structures: trees and graphs.", "The best choice depends on required operations and memory usage."], "Use a queue for print jobs that must be processed in arrival order.", ["data structures","data structure"]),
("Algorithm", "An algorithm is a finite sequence of precise steps for solving a problem.", ["Input and output must be defined.", "Each step must be unambiguous.", "Time and space complexity help compare solutions."], "Linear search checks elements one by one until the target is found or the array ends.", ["algorithm","algorithms"]),
("Arrays", "An array stores elements in indexed positions, usually with contiguous storage for fixed-size arrays.", ["Index-based access is O(1).", "Searching an unsorted array is O(n).", "Inserting in the middle may require shifting O(n) elements."], "In [10, 20, 30], index 1 contains 20 with zero-based indexing.", ["array","arrays"]),
("Linked lists", "A linked list stores elements in nodes connected by references or pointers.", ["Singly linked lists store a next pointer; doubly linked lists also store a previous pointer.", "Sequential traversal is O(n).", "Insertion after a known node is O(1)."], "A playlist can be represented by linked nodes for songs.", ["linked list","linked lists","singly linked list","doubly linked list"]),
("Stack", "A stack is a linear data structure that follows Last In, First Out (LIFO).", ["Push adds an item to the top.", "Pop removes the top item.", "Peek reads the top without removing it.", "These operations are usually O(1)."], "The undo history in an editor behaves like a stack.", ["stack","stacks","lifo"]),
("Queue", "A queue is a linear data structure that follows First In, First Out (FIFO).", ["Enqueue adds an item at the rear.", "Dequeue removes an item from the front.", "A properly implemented queue performs both operations in O(1)."], "Documents in a print queue are handled in arrival order.", ["queue","queues","fifo"]),
("Binary search", "Binary search finds a target in a sorted collection by repeatedly halving the search interval.", ["Compare the target with the middle item.", "Discard the half that cannot contain the target.", "Worst-case time complexity is O(log n); iterative extra space is O(1)."], "In [2, 4, 6, 8, 10], compare 8 with 6, then search the right half.", ["binary search"]),
("Bubble sort", "Bubble sort repeatedly compares adjacent elements and swaps them if they are in the wrong order.", ["Worst-case time O(n²).", "Optimized best-case time O(n) if no swaps occur.", "In-place and stable under the normal adjacent-swap implementation."], "[3, 1, 2] becomes [1, 3, 2], then [1, 2, 3].", ["bubble sort"]),
("Merge sort", "Merge sort is a divide-and-conquer algorithm that splits a list into halves, sorts them recursively, then merges the sorted halves.", ["Time complexity is O(n log n) in the best, average, and worst cases.", "Typical array implementation uses O(n) auxiliary space.", "Stable when equal elements from the left half are merged first."], "Split [5, 2, 4, 1] into [5, 2] and [4, 1], sort each, then merge.", ["merge sort","mergesort"]),
("Quick sort", "Quick sort selects a pivot, partitions data around it, and recursively sorts the resulting partitions.", ["Average time O(n log n).", "Worst-case time O(n²) with repeated badly unbalanced partitions.", "Usually in-place apart from the recursion stack."], "Partition [5, 2, 4, 1] around pivot 4, then sort values below and above 4.", ["quick sort","quicksort"]),
("Binary search tree", "A binary search tree (BST) is a binary tree in which keys in the left subtree are smaller than the node's key and keys in the right are larger, under a chosen duplicate policy.", ["In-order traversal produces sorted keys.", "Balanced trees support search, insert and delete in O(log n).", "An unbalanced tree can degrade to O(n)."], "Root 8, left child 4, right child 12.", ["bst","binary search tree","binary search trees"]),
("Breadth-first search", "Breadth-first search (BFS) visits graph vertices level by level from a starting vertex.", ["Uses a queue and a visited set.", "Finds shortest paths by edge count in an unweighted graph.", "Time O(V + E) with adjacency lists."], "Visit all immediate neighbors of A before visiting neighbors two edges away.", ["bfs","breadth first search","breadth-first search"]),
("Depth-first search", "Depth-first search (DFS) explores one path as deeply as possible before backtracking.", ["Uses recursion or an explicit stack.", "A visited set prevents loops in cyclic graphs.", "Time O(V + E) with adjacency lists."], "Explore A → B → D before returning to A's other branch.", ["dfs","depth first search","depth-first search"]),
("Time complexity", "Time complexity describes how an algorithm's operation count grows as input size increases.", ["O(1): constant.", "O(log n): logarithmic.", "O(n): linear.", "O(n log n): linearithmic.", "O(n²): quadratic."], "A loop over n elements is O(n); nested n-by-n loops are O(n²).", ["time complexity","big o","big-o","big o notation"]),
("Recursion", "Recursion is a technique in which a function calls itself on smaller instances until a base case is reached.", ["A base case stops further calls.", "The recursive case makes progress toward the base case.", "Calls consume stack space."], "factorial(n) = n × factorial(n − 1), with factorial(0) = 1.", ["recursion","recursive function"]),
("Computer networks", "A computer network is a group of interconnected devices that communicate and share data or resources using agreed protocols.", ["Devices communicate over wired or wireless links.", "Routers forward packets between networks.", "Protocols such as IP, TCP, UDP, DNS and HTTP define communication."], "A laptop accessing a remote website uses a network of interconnected routers and servers.", ["computer network","computer networks","networking","cn"]),
("FTP", "File Transfer Protocol (FTP) is an application-layer protocol for transferring files between a client and a server.", ["FTP generally uses TCP port 21 for its control connection.", "Data transfer uses a separate data connection, depending on active or passive mode.", "Traditional FTP does not encrypt credentials or files; SFTP or FTPS are secure alternatives."], "A client uploads a file to an FTP server.", ["ftp","file transfer protocol"]),
("HTTP", "Hypertext Transfer Protocol (HTTP) is an application-layer request-response protocol used to transfer web resources.", ["Clients send requests such as GET or POST.", "Servers return status codes and response bodies.", "HTTPS adds transport encryption through TLS."], "A browser sends GET /index.html to fetch a website page.", ["http","https","hypertext transfer protocol"]),
("TCP", "Transmission Control Protocol (TCP) is a connection-oriented transport-layer protocol that provides a reliable, ordered byte stream.", ["Uses acknowledgments and retransmissions.", "A three-way handshake establishes a connection.", "Includes flow control and congestion control."], "File transfers commonly use TCP when ordered and reliable delivery matters.", ["tcp","transmission control protocol"]),
("UDP", "User Datagram Protocol (UDP) is a connectionless transport-layer protocol that sends independent datagrams.", ["No connection handshake.", "No built-in guarantee of delivery or ordering.", "Low protocol overhead; useful where application-level handling is appropriate."], "DNS queries and many real-time media applications use UDP.", ["udp","user datagram protocol"]),
("DNS", "The Domain Name System (DNS) resolves domain names to IP addresses and other records.", ["Resolvers query DNS servers.", "The hierarchical namespace includes root, top-level, and authoritative servers.", "Caching reduces repeat lookup delays."], "A browser resolves example.com before connecting to its server.", ["dns","domain name system"]),
("OSI model", "The OSI model is a seven-layer conceptual framework for network communication.", ["Physical, Data Link, Network, Transport, Session, Presentation, Application.", "Each layer describes a particular set of communication responsibilities.", "The TCP/IP model used in practice groups some OSI layers."], "IP belongs to the network layer; TCP to transport; HTTP to application.", ["osi","osi model","seven layers"]),
("IP address", "An IP address identifies an interface on an IP network and is used for packet routing.", ["IPv4 addresses are 32 bits.", "IPv6 addresses are 128 bits.", "A subnet prefix identifies a network portion."], "192.168.1.10 is a typical private IPv4 address.", ["ip","ip address","ipv4","ipv6"]),
("Software engineering", "Software engineering is a systematic approach to developing, testing, deploying, and maintaining software.", ["Requirements describe what a system should do.", "Design defines how components and data work together.", "Implementation, testing, maintenance and project management support quality."], "Building Campus Bazaar involves frontend, backend, data storage, integration and testing.", ["software engineering","se"]),
("SDLC", "The Software Development Life Cycle (SDLC) describes the stages used to plan, build, test, deliver and maintain software.", ["Requirements analysis and planning.", "Design and implementation.", "Testing, deployment and maintenance.", "Models such as waterfall, iterative and agile organize these stages differently."], "A student portal project starts with requirements, then designs and implements features before testing them.", ["sdlc","software development life cycle"]),
("Agile", "Agile is an iterative approach to software development emphasizing collaboration, feedback, and adaptation to change.", ["Deliver working software incrementally.", "Review progress regularly.", "Adapt plans as requirements evolve."], "A team demonstrates login in one iteration and resource upload in the next.", ["agile","agile development","agile methodology"]),
("Database", "A database is an organized collection of data designed for storage, retrieval and modification.", ["Relational databases organize information in tables.", "Primary keys uniquely identify rows; foreign keys link related rows.", "A DBMS manages query execution and data integrity."], "A student table can link to uploads through a student ID.", ["database","databases","dbms","database management system"]),
("SQL", "Structured Query Language (SQL) is used to query and manage relational databases.", ["SELECT retrieves records.", "INSERT adds records; UPDATE changes them; DELETE removes them.", "WHERE filters rows and JOIN combines related tables."], "SELECT name FROM Students WHERE department = 'DS';", ["sql","structured query language"]),
("Normalization", "Database normalization organizes relational tables to reduce redundancy and insertion, update and deletion anomalies.", ["1NF requires atomic values.", "2NF removes partial dependency of non-key attributes on a candidate key.", "3NF addresses inappropriate transitive dependencies."], "Store department names in a Department table instead of repeating them in every student record.", ["normalization","database normalization","1nf","2nf","3nf"]),
("Machine learning", "Machine learning (ML) builds models that learn patterns from data to make predictions or decisions without explicit task-specific rules for every case.", ["Supervised learning uses labeled examples.", "Unsupervised learning discovers patterns without target labels.", "Performance should be evaluated on unseen data."], "A trained classifier can identify a document's subject from its text.", ["ml","machine learning"]),
("Regression", "Regression is a supervised-learning task that predicts a continuous numerical target.", ["Linear regression estimates a relationship between features and a numerical target.", "Train/test splits assess generalization.", "Common metrics include MAE, MSE, RMSE and R²."], "Predict a student's final marks from attendance and study hours.", ["regression","linear regression"]),
("Classification", "Classification is a supervised-learning task that predicts a category or class label.", ["Binary classification has two classes; multiclass has more.", "Metrics include accuracy, precision, recall and F1-score.", "A confusion matrix summarizes prediction outcomes."], "Predict pass or fail rather than the exact final marks.", ["classification","classifier"]),
("K-nearest neighbors", "K-nearest neighbors (KNN) predicts using the closest training observations according to a distance metric.", ["For classification, neighbors vote; for regression, they can be averaged.", "Feature scaling matters when feature ranges differ.", "Choose k using validation data."], "Classify an unseen data point by the majority label of its three nearest neighbors.", ["knn","k-nearest neighbors","k nearest neighbors"]),
("Supervised learning", "Supervised learning trains a model using examples paired with known target labels or values.", ["Classification predicts categories.", "Regression predicts continuous values.", "Separate training and evaluation data to measure generalization."], "Emails labeled spam or not spam can train a spam classifier.", ["supervised learning"]),
("Unsupervised learning", "Unsupervised learning finds structure in data without predefined target labels.", ["Clustering groups similar observations.", "Dimensionality reduction represents data with fewer features.", "Results should be interpreted against domain knowledge."], "K-means can group customers by similar purchase patterns.", ["unsupervised learning","clustering"]),
("Linear algebra", "Linear algebra studies vectors, matrices, linear transformations, and systems of linear equations.", ["Vectors represent quantities with multiple components.", "Matrices represent linear maps and organize linear equations.", "Rank, determinant and eigenvalues describe important matrix properties."], "A matrix can transform a 2D point by rotation, scaling or reflection.", ["linear algebra"]),
("Matrix", "A matrix is a rectangular array of numbers arranged in rows and columns.", ["An m × n matrix has m rows and n columns.", "Two matrices of the same size can be added element-wise.", "Matrix multiplication AB requires columns of A to equal rows of B."], "A 2 × 3 matrix has two rows and three columns.", ["matrix","matrices"]),
("Vector", "A vector represents a quantity or element of a vector space, often as an ordered list of components.", ["Vectors can be added and multiplied by scalars.", "The dot product measures a form of alignment.", "Linear combinations generate spans."], "The vector (3, 4) has Euclidean length 5.", ["vector","vectors"]),
("Probability", "Probability measures uncertainty about an event, using values from 0 to 1.", ["0 represents an impossible event and 1 a certain event.", "Conditional probability describes likelihood given another event.", "Experimental probability estimates likelihood from observations."], "For a fair coin, the probability of heads is 1/2.", ["probability","probability theory"]),
("Object-oriented programming", "Object-oriented programming (OOP) organizes software around objects that combine state and behavior.", ["Encapsulation groups data and methods.", "Abstraction focuses on essential behavior.", "Inheritance and polymorphism allow reuse and interchangeable behavior."], "A Student class can contain name, roll number, and a method to upload a resource.", ["oop","object oriented programming","object-oriented programming"]),
("REST API", "A REST-style API exposes resources through standard HTTP methods and representations, commonly JSON.", ["GET reads; POST creates; PUT/PATCH updates; DELETE removes.", "Status codes communicate outcomes.", "Authentication protects restricted operations."], "GET /api/courses returns available academic courses.", ["rest","rest api","api","application programming interface"]),
("LLM", "A large language model (LLM) is a neural model trained to process and generate text.", ["It predicts language based on learned patterns and input context.", "It can explain concepts and generate code, but can make mistakes.", "Outputs should be checked against reliable evidence."], "An academic assistant uses an LLM to explain binary search.", ["llm","large language model"]),
("RAG", "Retrieval-augmented generation (RAG) combines retrieval of relevant documents with language-model generation.", ["Index documents and retrieve chunks relevant to the query.", "Provide selected context to a language model.", "Generate a focused answer with source attribution.", "Irrelevant retrieval must be filtered before generation."], "A study assistant retrieves a networking handout before explaining FTP.", ["rag","retrieval augmented generation","retrieval-augmented generation"]),
("Business data analytics", "Business data analytics uses data and analytical methods to support business decisions.", ["Data collection and preparation.", "Descriptive, diagnostic, predictive and prescriptive analysis.", "Communicate findings through reports and dashboards."], "Analyze sales trends to forecast future demand.", ["bda","business data analytics"]),
("Applied computing", "Applied computing uses computational methods and technologies to solve practical problems.", ["Includes programming and software tools.", "Integrates domain-specific knowledge.", "Focuses on building useful, efficient systems."], "Automating a university's resource-management workflow.", ["apc","applied computing"]),
]

def clean_text(text):
    return re.sub(r"[^a-z0-9\s-]+"," ",str(text).lower()).strip()

def find_topic(query):
    q=clean_text(query)
    q=re.sub(r"\s+"," ",q)
    # Exact/basic definition requests only: never replace a detailed or comparative request with a generic canned answer.
    q=re.sub(r"^(?:please\s+)?(?:what (?:is|are)|define|explain|describe|tell me about|give me (?:a |the )?definition of|full form of|meaning of|introduce)\s+(?:the |a |an )?","",q)
    q=re.sub(r"^what does\s+","",q)
    q=re.sub(r"\s+(?:stand for|mean|in simple words|briefly|please|with (?:an )?example|full form)$","",q)
    q=q.strip()
    for topic in TOPICS:
        if q in topic[4]:return topic
    return None

def answer_for(topic):
    title,definition,points,example,_=topic
    return f"## {title}\n\n{definition}\n\n**Key points**\n"+ "\n".join("- "+x for x in points) + f"\n\n**Example**\n\n{example}"

_GENERIC=set(ENGLISH_STOP_WORDS)|{"explain","define","describe","difference","between","examples","example","concept","concepts","topic","topics","mean","meaning","stand","form","give","tell","please","simple","briefly","work","working","main","important"}
_EXPANSIONS={"ds":"data science","dsa":"data structures algorithms","ftp":"file transfer protocol","bfs":"breadth first search","dfs":"depth first search","bst":"binary search tree","ml":"machine learning","tcp":"transmission control protocol","udp":"user datagram protocol","dns":"domain name system","oop":"object oriented programming","sdlc":"software development life cycle","sql":"structured query language","rag":"retrieval augmented generation","knn":"nearest neighbors"}
def expand_query(question):
    return re.sub(r"\b(?:ds|dsa|ftp|bfs|dfs|bst|ml|tcp|udp|dns|oop|sdlc|sql|rag|knn)\b",lambda m:m.group()+" "+_EXPANSIONS[m.group().lower()],question,flags=re.I)
def tokens(t):
    return {w for w in re.findall(r"[a-z0-9]+",str(t).lower()) if len(w)>1 and w not in _GENERIC}
def relevant_hits(question,hits):
    """Conservative relevance floor + lexical evidence; skip cover pages and duplicates."""
    terms=tokens(expand_query(question))
    if not terms:return []
    output=[];seen=set()
    for hit in hits or []:
        text=hit.get("text","");filename=str(hit.get("filename",""))
        score=float(hit.get("score",0) or 0)
        if "proposal" in filename.lower() and not re.search(r"\bproposal\b",question,re.I):continue
        if re.search(r"\bsubmitted\s+by\b",text[:400],re.I):continue
        found=terms & tokens(text)
        if not found or len(found)<(len(terms) if len(terms)<=3 else max(2,(len(terms)+1)//2)) or score<0.055:continue
        # Keep each distinct chunk once; for chat, a further per-file filter applies.
        fingerprint=" ".join(text.split()).casefold()
        if fingerprint in seen:continue
        seen.add(fingerprint);output.append(hit)
    return output

def concise_extracts(question,hits):
    terms=tokens(expand_query(question));collected=[];seen_files=set();seen_sentences=set()
    for hit in hits:
        filename=hit.get("filename","Document")
        if filename in seen_files: continue
        sentences=re.split(r"(?<=[.!?])\s+|\n",hit["text"])
        candidates=[]
        for sentence in sentences:
            sentence=" ".join(sentence.split())
            # Reject mangled mathematical glyphs, cover pages and long OCR runs.
            overlap=terms & tokens(sentence)
            if len(overlap)<min(2,len(terms)) or not 30<=len(sentence)<=360 or re.search(r"[\ufffd\u25a0\u25a1\ue000-\uf8ff]",sentence) or re.search(r"submitted by|registration no|student\.uet\.edu",sentence,re.I):continue
            fingerprint=sentence.casefold()
            if fingerprint in seen_sentences:continue
            candidates.append((len(overlap),sentence,fingerprint))
        if not candidates:continue
        candidates.sort(key=lambda x:-x[0])
        _,sentence,fingerprint=candidates[0];seen_sentences.add(fingerprint);seen_files.add(filename)
        collected.append((hit,sentence))
        if len(collected)>=2:break
    return collected
